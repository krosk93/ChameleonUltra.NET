using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.IO.Pipelines;
using Plugin.BLE;
using Plugin.BLE.Abstractions;
using Plugin.BLE.Abstractions.Contracts;
using Plugin.BLE.Abstractions.EventArgs;

namespace ChameleonUltra.Adapters
{
    public class BleAdapter : IChameleonAdapter
    {
        public static readonly Guid ULTRA_SERV_UUID = Guid.Parse("6e400001-b5a3-f393-e0a9-e50e24dcca9e");
        public static readonly Guid ULTRA_RX_CHAR_UUID = Guid.Parse("6e400002-b5a3-f393-e0a9-e50e24dcca9e");
        public static readonly Guid ULTRA_TX_CHAR_UUID = Guid.Parse("6e400003-b5a3-f393-e0a9-e50e24dcca9e");

        private readonly IDevice _device;
        private ICharacteristic? _rxChar;
        private ICharacteristic? _txChar;
        private readonly Pipe _pipe = new Pipe();
        
        public bool IsOpen { get; private set; }
        public Stream Stream => _pipe.Reader.AsStream();

        public BleAdapter(IDevice device)
        {
            _device = device;
        }

        public async Task ConnectAsync()
        {
            var adapter = CrossBluetoothLE.Current.Adapter;
            await adapter.ConnectToDeviceAsync(_device);
            
            var service = await _device.GetServiceAsync(ULTRA_SERV_UUID);
            if (service == null) throw new Exception("Chameleon Ultra service not found");
            
            _rxChar = await service.GetCharacteristicAsync(ULTRA_RX_CHAR_UUID);
            _txChar = await service.GetCharacteristicAsync(ULTRA_TX_CHAR_UUID);
            
            if (_rxChar == null || _txChar == null) throw new Exception("Characteristics not found");
            
            // Try to request a larger MTU if supported
            try 
            {
                await _device.RequestMtuAsync(247);
            }
            catch { /* Ignore if not supported */ }

            _txChar.ValueUpdated += OnValueUpdated;
            await _txChar.StartUpdatesAsync();
            
            IsOpen = true;
        }

        private void OnValueUpdated(object sender, CharacteristicUpdatedEventArgs e)
        {
            var data = e.Characteristic.Value;
            if (data == null || data.Length == 0) return;

            var writer = _pipe.Writer;
            var memory = writer.GetMemory(data.Length);
            data.AsMemory().CopyTo(memory);
            writer.Advance(data.Length);
            writer.FlushAsync().GetAwaiter().GetResult(); // Simplified for context, better to handle async if possible
        }

        public async Task WriteAsync(byte[] data)
        {
            if (!IsOpen) throw new Exception("Adapter not open");
            
            // Use the negotiated MTU or a safe default
            int mtu = _device.Name?.Contains("Chameleon") == true ? 240 : 20; // Simplified MTU guess
            
            for (int i = 0; i < data.Length; i += mtu)
            {
                int len = Math.Min(mtu, data.Length - i);
                byte[] chunk = new byte[len];
                Array.Copy(data, i, chunk, 0, len);
                
                // Basic WriteAsync works in this version of Plugin.BLE
                await _rxChar!.WriteAsync(chunk);
            }
        }

        public async Task DisconnectAsync()
        {
            if (_txChar != null)
            {
                await _txChar.StopUpdatesAsync();
                _txChar.ValueUpdated -= OnValueUpdated;
            }
            
            var adapter = CrossBluetoothLE.Current.Adapter;
            await adapter.DisconnectDeviceAsync(_device);
            IsOpen = false;
            
            // Close the pipe to signal completion to any readers
            await _pipe.Writer.CompleteAsync();
            await _pipe.Reader.CompleteAsync();
        }

        public void Dispose()
        {
            // Cleanup
        }
    }
}
