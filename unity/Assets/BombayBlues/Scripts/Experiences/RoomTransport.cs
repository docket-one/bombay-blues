using System;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;

namespace BombayBlues.Experiences
{
    // All transport work is independent of Unity objects. Main thread drains a bounded inbox.
    internal sealed class RoomTransport : IDisposable
    {
        // Explicit QA-only opt-in. ADB reverse keeps the untrusted prototype off the LAN.
        internal const string Local = "ws://127.0.0.1:8765";
        internal static string Room
        {
            get
            {
#if DEVELOPMENT_BUILD || UNITY_EDITOR
                var number = CardboardXR.Stereo.LaunchOptions.GetInt("qaRoom", 0);
                if (number >= 100000 && number <= 999999) return number.ToString("D6");
#endif
                return null;
            }
        }

        readonly ClientWebSocket socket = new ClientWebSocket();
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        readonly ConcurrentQueue<byte[]> input = new ConcurrentQueue<byte[]>();
        readonly ConcurrentQueue<byte[]> output = new ConcurrentQueue<byte[]>();
        readonly SemaphoreSlim ready = new SemaphoreSlim(0);
        public volatile bool Ended;
        public bool Read(out byte[] packet) => input.TryDequeue(out packet);
        public void Send(byte[] packet)
        {
            if (Ended || output.Count >= 8) return;
            output.Enqueue(packet);
            ready.Release();
        }
        public async Task Run(string url)
        {
            try
            {
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                {
                    timeout.CancelAfter(7000);
                    await socket.ConnectAsync(new Uri(url),timeout.Token).ConfigureAwait(false);
                }
                var tx = WriteLoop();
                var rx = ReadLoop();
                await Task.WhenAny(tx,rx).ConfigureAwait(false);
                stop.Cancel();
                await Task.WhenAll(tx,rx).ConfigureAwait(false);
            }
            catch (Exception) { /* On failure the race continues offline. */ }
            finally { Ended = true; socket.Dispose(); }
        }
        async Task WriteLoop()
        {
            while (true)
            {
                await ready.WaitAsync(stop.Token).ConfigureAwait(false);
                if (output.TryDequeue(out var data))
                    await socket.SendAsync(new ArraySegment<byte>(data),WebSocketMessageType.Binary,true,stop.Token).ConfigureAwait(false);
            }
        }
        async Task ReadLoop()
        {
            var buf = new byte[642];
            while (true)
            {
                int n=0;
                WebSocketReceiveResult result;
                do {
                    if (n==buf.Length) return;
                    result=await socket.ReceiveAsync(new ArraySegment<byte>(buf,n,buf.Length-n),stop.Token).ConfigureAwait(false);
                    if(result.MessageType!=WebSocketMessageType.Binary) return;
                    n+=result.Count;
                } while(!result.EndOfMessage);
                if(n<2 || input.Count>=128) return;
                var copy=new byte[n];
                Buffer.BlockCopy(buf,0,copy,0,n);
                input.Enqueue(copy);
            }
        }
        public void Dispose() { stop.Cancel(); }
    }
}
