using System;
using System.IO;
using System.IO.Ports;
using System.Threading.Tasks;

namespace ChameleonUltra.Adapters
{
    public class SerialAdapter : IChameleonAdapter
    {
        private readonly SerialPort _serialPort;
        
        public bool IsOpen => _serialPort.IsOpen;
        public Stream Stream => _serialPort.BaseStream;

        public SerialAdapter(string portName, int baudRate = 115200)
        {
            _serialPort = new SerialPort(portName, baudRate, Parity.None, 8, StopBits.One)
            {
                ReadTimeout = 5000,
                WriteTimeout = 5000,
                DtrEnable = true,
                RtsEnable = true
            };
        }

        public Task ConnectAsync()
        {
            if (!_serialPort.IsOpen)
            {
                _serialPort.Open();
            }
            return Task.CompletedTask;
        }

        public Task DisconnectAsync()
        {
            if (_serialPort.IsOpen)
            {
                _serialPort.Close();
            }
            return Task.CompletedTask;
        }

        public async Task WriteAsync(byte[] data)
        {
            if (!_serialPort.IsOpen) throw new Exception("Serial port not open");
            await _serialPort.BaseStream.WriteAsync(data, 0, data.Length);
            await _serialPort.BaseStream.FlushAsync();
        }

        public void Dispose()
        {
            _serialPort?.Dispose();
        }
    }
}
