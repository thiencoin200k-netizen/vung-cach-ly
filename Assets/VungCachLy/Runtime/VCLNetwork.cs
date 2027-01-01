using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;

namespace VungCachLy
{
    // Two-player TCP session. Workers only handle strings, all Unity state stays on the main thread.
    public sealed class VCLNetwork : IDisposable
    {
        public readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();
        TcpListener listener;
        TcpClient client;
        StreamWriter writer;
        CancellationTokenSource cancellation = new CancellationTokenSource();
        readonly object gate = new object();
        public volatile bool connected;
        public bool server;
        public const int Port = 28760;

        public void Host(int port = Port)
        {
            server = true;
            listener = new TcpListener(IPAddress.Any, port > 0 ? port : Port);
            listener.Start(1);
            new Thread(() =>
            {
                try
                {
                    while (!cancellation.IsCancellationRequested)
                    {
                        client = listener.AcceptTcpClient();
                        Attach();
                    }
                }
                catch (Exception e) { Report(e); }
            }) { IsBackground = true }.Start();
        }

        public void Join(string address, int port = Port)
        {
            new Thread(() =>
            {
                try
                {
                    client = new TcpClient();
                    var result = client.BeginConnect(address, port > 0 ? port : Port, null, null);
                    if (!result.AsyncWaitHandle.WaitOne(8000)) throw new IOException("Hết thời gian chờ kết nối.");
                    client.EndConnect(result);
                    Attach();
                }
                catch (Exception e) { Report(e); }
            }) { IsBackground = true }.Start();
        }

        void Attach()
        {
            if (cancellation.IsCancellationRequested) { client.Close(); return; }
            client.NoDelay = true;
            writer = new StreamWriter(client.GetStream()) { AutoFlush = true };
            connected = true;
            incoming.Enqueue("CONNECTED");
            using (var reader = new StreamReader(client.GetStream()))
            {
                while (!cancellation.IsCancellationRequested)
                {
                    // Bounded line framing prevents a peer allocating unbounded memory.
                    var text = new System.Text.StringBuilder();
                    int next;
                    while ((next = reader.Read()) != -1 && next != '\n')
                    {
                        if (text.Length >= 32768) throw new IOException("Gói tin vượt giới hạn.");
                        text.Append((char)next);
                    }
                    if (next == -1) break;
                    if (incoming.Count > 256) throw new IOException("Quá nhiều gói tin.");
                    incoming.Enqueue(text.ToString());
                }
            }
            connected = false;
            if (!cancellation.IsCancellationRequested) incoming.Enqueue("DISCONNECTED");
        }

        public void Send(string value)
        {
            if (!connected || writer == null) return;
            try { lock (gate) writer.WriteLine(value); }
            catch (Exception e) { Report(e); }
        }

        void Report(Exception error)
        {
            connected = false;
            if (!cancellation.IsCancellationRequested) incoming.Enqueue("ERROR " + error.Message);
        }

        public void Dispose()
        {
            cancellation.Cancel();
            connected = false;
            listener?.Stop();
            client?.Close();
        }
    }

    [Serializable]
    public class VCLPacket
    {
        public string kind;
        public int id;
        public Vector3 position;
        public float yaw;
        public float pitch;
        public bool crouch;
        public Vector2 axis;
        public bool sprint;
        public string target;
        public bool enabled;
        public Vector3 point;
        public string message;
    }
}
