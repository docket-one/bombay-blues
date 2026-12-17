using System;
using System.Threading;
using System.Threading.Tasks;
using BombayBlues.Experiences;

static class TransportTest
{
    static byte[] Next(RoomTransport client)
    {
        for (int i = 0; i < 500 && !client.Ended; i++)
        {
            if (client.Read(out var packet)) return packet;
            Thread.Sleep(10);
        }
        throw new Exception("Room disconnected or timed out");
    }

    static void Expect(byte[] packet, int type, int id, int length)
    {
        if (packet.Length != length || packet[0] != type || packet[1] != id)
            throw new Exception("Unexpected room message");
    }

    static void Main(string[] args)
    {
        foreach (var kind in new[] { "race", "watch" })
        {
            string url = args[0] + "/" + kind + "_transport";
            using (var host = new RoomTransport())
            using (var guest = new RoomTransport())
            {
                Task first = host.Run(url);
                Expect(Next(host), 32, 1, 2);
                Task second = guest.Run(url);
                Expect(Next(guest), 32, 2, 2);
                if (kind == "watch")
                {
                    var message = new byte[11];
                    message[0] = 36;
                    message[2] = 1;
                    BitConverter.GetBytes(17.25).CopyTo(message, 3);
                    host.Send(message);
                    var received = Next(guest);
                    Expect(received, 36, 1, 11);
                    if (BitConverter.ToDouble(received, 3) != 17.25) throw new Exception("Time mismatch");
                }
                else
                {
                    var message = new byte[24];
                    message[0] = 33;
                    BitConverter.GetBytes(1.5f).CopyTo(message, 4);
                    guest.Send(message);
                    var received = Next(host);
                    Expect(received, 33, 2, 24);
                    if (BitConverter.ToSingle(received, 4) != 1.5f) throw new Exception("Position mismatch");
                    var audio = new byte[642];
                    audio[0] = 35;
                    audio[641] = 123;
                    host.Send(audio);
                    var sample = Next(guest);
                    Expect(sample, 35, 1, 642);
                    if (sample[641] != 123) throw new Exception("Audio mismatch");
                }
                guest.Dispose();
                Expect(Next(host), 34, 2, 2);
                host.Dispose();
                if (!Task.WaitAll(new[] { first, second }, 5000)) throw new Exception("Failed to leave");
                Console.WriteLine("PASS " + kind + " C# peers");
            }
        }
    }
}
