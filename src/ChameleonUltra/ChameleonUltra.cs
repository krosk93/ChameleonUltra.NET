using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ChameleonUltra.Adapters;
using ChameleonUltra.Helpers;
using ChameleonUltra.Models;

namespace ChameleonUltra
{
    public class ChameleonUltra : IDisposable
    {
        private static readonly byte[] START_OF_FRAME = { 0x11, 0xEF };
        private readonly IChameleonAdapter _adapter;
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private readonly Dictionary<Cmd, TaskCompletionSource<UltraFrame>> _pendingResponses = new Dictionary<Cmd, TaskCompletionSource<UltraFrame>>();
        private CancellationTokenSource? _readCts;
        private Task? _readTask;

        public event EventHandler<UltraFrame>? ResponseReceived;
        public event EventHandler<Exception>? ErrorOccurred;
        public event EventHandler? Connected;
        public event EventHandler? Disconnected;

        public ChameleonUltra(IChameleonAdapter adapter)
        {
            _adapter = adapter;
        }

        public async Task ConnectAsync()
        {
            if (_adapter.IsOpen) return;
            await _adapter.ConnectAsync();
            
            _readCts = new CancellationTokenSource();
            _readTask = Task.Run(() => ReadLoop(_readCts.Token));
            
            Connected?.Invoke(this, EventArgs.Empty);
        }

        public async Task DisconnectAsync()
        {
            _readCts?.Cancel();
            await (_readTask ?? Task.CompletedTask);
            await _adapter.DisconnectAsync();
            Disconnected?.Invoke(this, EventArgs.Empty);
        }

        private async Task ReadLoop(CancellationToken ct)
        {
            var buffer = new List<byte>();
            var stream = _adapter.Stream;
            byte[] readBuf = new byte[1024];

            try
            {
                while (!ct.IsCancellationRequested)
                {
                    // This is a simplified read loop. 
                    // In a production library, we'd use PipeReader or a more efficient buffer handling.
                    int bytesRead = await _adapter.Stream.ReadAsync(readBuf, 0, readBuf.Length, ct);
                    if (bytesRead == 0) break;

                    buffer.AddRange(readBuf.Take(bytesRead));

                    while (buffer.Count >= 10)
                    {
                        int sofIdx = -1;
                        for (int i = 0; i <= buffer.Count - 2; i++)
                        {
                            if (buffer[i] == START_OF_FRAME[0] && buffer[i + 1] == START_OF_FRAME[1])
                            {
                                sofIdx = i;
                                break;
                            }
                        }

                        if (sofIdx == -1)
                        {
                            buffer.Clear();
                            break;
                        }

                        if (sofIdx > 0)
                        {
                            buffer.RemoveRange(0, sofIdx);
                        }

                        if (buffer.Count < 10) break;

                        // Header LRC check
                        byte headLrc = ChecksumHelpers.CalcLrc(buffer.ToArray(), 2, 6);
                        if (headLrc != buffer[8])
                        {
                            buffer.RemoveAt(0);
                            continue;
                        }

                        ushort dataLen = (ushort)((buffer[6] << 8) | buffer[7]);
                        int frameLen = 10 + dataLen;

                        if (buffer.Count < frameLen) break;

                        // Data LRC check
                        if (dataLen > 0)
                        {
                            byte dataLrc = ChecksumHelpers.CalcLrc(buffer.ToArray(), 9, dataLen);
                            if (dataLrc != buffer[frameLen - 1])
                            {
                                buffer.RemoveAt(0);
                                continue;
                            }
                        }
                        else
                        {
                            // If no data, the last byte is the head lrc? 
                            // Wait, JS code: 
                            // const lenFrame = concated.readUInt16BE(6) + 10
                            // if (bufLrc(concated.subarray(9, lenFrame - 1)) !== concated[lenFrame - 1])
                            // If dataLen is 0, lenFrame is 10. subarray(9, 9) is empty. bufLrc of empty is 0x100? 
                            // Let's check bufLrc of empty buffer. 0x100 & 0xFF = 0.
                        }

                        var frameBuf = buffer.Take(frameLen).ToArray();
                        var frame = new UltraFrame(frameBuf);
                        buffer.RemoveRange(0, frameLen);

                        ProcessFrame(frame);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(this, ex);
            }
        }

        private void ProcessFrame(UltraFrame frame)
        {
            ResponseReceived?.Invoke(this, frame);
            
            lock (_pendingResponses)
            {
                if (_pendingResponses.TryGetValue(frame.Cmd, out var tcs))
                {
                    tcs.TrySetResult(frame);
                    _pendingResponses.Remove(frame.Cmd);
                }
            }
        }

        public async Task<UltraFrame> SendCommandAsync(Cmd cmd, UltraResCode status = 0, byte[]? data = null, int timeoutMs = 5000)
        {
            data = data ?? Array.Empty<byte>();
            
            // sof (2) + cmd (2) + status (2) + data len (2) + head lrc (1) + data (n) + data lrc (1)
            byte[] buf = new byte[10 + data.Length];
            buf[0] = START_OF_FRAME[0];
            buf[1] = START_OF_FRAME[1];
            buf[2] = (byte)((ushort)cmd >> 8);
            buf[3] = (byte)((ushort)cmd & 0xFF);
            buf[4] = (byte)((ushort)status >> 8);
            buf[5] = (byte)((ushort)status & 0xFF);
            buf[6] = (byte)(data.Length >> 8);
            buf[7] = (byte)(data.Length & 0xFF);
            buf[8] = ChecksumHelpers.CalcLrc(buf, 2, 6);
            
            if (data.Length > 0)
            {
                Array.Copy(data, 0, buf, 9, data.Length);
                buf[buf.Length - 1] = ChecksumHelpers.CalcLrc(data, 0, data.Length);
            }
            else
            {
                buf[buf.Length - 1] = 0; // LRC of empty data is 0
            }

            var tcs = new TaskCompletionSource<UltraFrame>();
            lock (_pendingResponses)
            {
                _pendingResponses[cmd] = tcs;
            }

            await _sendLock.WaitAsync();
            try
            {
                await _adapter.WriteAsync(buf);
            }
            finally
            {
                _sendLock.Release();
            }

            var timeoutTask = Task.Delay(timeoutMs);
            if (await Task.WhenAny(tcs.Task, timeoutTask) == timeoutTask)
            {
                lock (_pendingResponses) { _pendingResponses.Remove(cmd); }
                throw new TimeoutException($"Command {cmd} timed out after {timeoutMs}ms");
            }

            var resp = await tcs.Task;
            if (!resp.IsSuccess)
                throw new Exception($"Command {cmd} failed: {resp.ErrMsg}");

            return resp;
        }

        // Example high-level commands
        
        public async Task<string> GetAppVersionAsync()
        {
            var resp = await SendCommandAsync(Cmd.GET_APP_VERSION);
            return $"{resp.Data[0]}.{resp.Data[1]}";
        }

        public async Task<DeviceMode> GetDeviceModeAsync()
        {
            var resp = await SendCommandAsync(Cmd.GET_DEVICE_MODE);
            return (DeviceMode)resp.Data[0];
        }

        public async Task SetDeviceModeAsync(DeviceMode mode)
        {
            await SendCommandAsync(Cmd.CHANGE_DEVICE_MODE, data: new[] { (byte)mode });
        }

        public async Task<Hf14aTagInfo> ScanHf14aAsync()
        {
            var resp = await SendCommandAsync(Cmd.HF14A_SCAN);
            return Hf14aTagInfo.FromBuffer(resp.Data);
        }

        public async Task<byte[]> ReadMf1BlockAsync(byte block, Mf1KeyType keyType, byte[] key)
        {
            if (key.Length != 6) throw new ArgumentException("Key must be 6 bytes");
            
            // Format: [keyType(1)][block(1)][key(6)]
            byte[] data = new byte[8];
            data[0] = (byte)keyType;
            data[1] = block;
            Array.Copy(key, 0, data, 2, 6);

            var resp = await SendCommandAsync(Cmd.MF1_READ_ONE_BLOCK, data: data);
            return resp.Data;
        }

        public async Task<Mf1CheckKeysOfSectorsRes> CheckMf1KeysOfSectorsAsync(byte[] mask, List<byte[]> keys)
        {
            if (mask.Length != 10) throw new ArgumentException("Mask must be 10 bytes");
            foreach (var key in keys) if (key.Length != 6) throw new ArgumentException("Each key must be 6 bytes");

            byte[] data = new byte[10 + keys.Count * 6];
            Array.Copy(mask, 0, data, 0, 10);
            for (int i = 0; i < keys.Count; i++)
            {
                Array.Copy(keys[i], 0, data, 10 + i * 6, 6);
            }

            var resp = await SendCommandAsync(Cmd.MF1_CHECK_KEYS_OF_SECTORS, data: data);
            return Mf1CheckKeysOfSectorsRes.FromCmd2012(resp.Data);
        }

        public void Dispose()
        {
            _readCts?.Dispose();
            _sendLock?.Dispose();
        }
    }
}
