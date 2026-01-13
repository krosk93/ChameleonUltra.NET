using System;
using System.IO;
using System.Threading.Tasks;

namespace ChameleonUltra.Adapters
{
    public interface IChameleonAdapter : IDisposable
    {
        bool IsOpen { get; }
        Stream Stream { get; }
        
        Task ConnectAsync();
        Task DisconnectAsync();
        Task WriteAsync(byte[] data);
        
        // Event for when data is received? 
        // Or just let ChameleonUltra read from the stream.
        // Given BLE is packet-based, a Stream wrapper might be useful.
    }
}
