using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

// Prototype transport. All Unity state is read/written on the main thread.
public sealed class ArenaWire : IDisposable {
    public struct Event { public int peer; public string data; public double arrivedAt; }
    public static double MonotonicTime => (double)System.Diagnostics.Stopwatch.GetTimestamp() /
        System.Diagnostics.Stopwatch.Frequency;
    // One writer owns each socket. Reliable messages remain in FIFO order;
    // an unsent world snapshot is superseded by the next host physics state.
    internal sealed class Outbox {
        const int MaxReliable = 256;
        readonly LinkedList<string> frames = new LinkedList<string>();
        LinkedListNode<string> snapshot;
        bool finished, aborted;

        public bool Enqueue(string frame, bool replaceSnapshot) {
            lock (frames) {
                if (finished) return false;
                if (replaceSnapshot) {
                    if (snapshot != null) frames.Remove(snapshot);
                    snapshot = frames.AddLast(frame);
                } else {
                    if (frames.Count - (snapshot == null ? 0 : 1) >= MaxReliable) {
                        // Missing a command would desync this peer. End its
                        // connection; other players and the host keep ticking.
                        Finish(false);
                        return false;
                    }
                    frames.AddLast(frame);
                }
                Monitor.Pulse(frames);
                return true;
            }
        }

        public bool Read(out string frame) {
            lock (frames) {
                while (frames.Count == 0 && !finished) Monitor.Wait(frames);
                frame = null;
                if (frames.Count == 0) return false;
                var first = frames.First;
                frame = first.Value;
                if (first == snapshot) snapshot = null;
                frames.RemoveFirst();
                return true;
            }
        }

        public void Finish(bool drain) {
            lock (frames) {
                finished = true;
                if (!drain) {
                    aborted = true;
                    frames.Clear();
                    snapshot = null;
                }
                Monitor.PulseAll(frames);
            }
        }

        public bool Aborted { get { lock (frames) return aborted; } }
        public void WaitForPeerClose() {
            lock (frames) {
                if (!aborted) Monitor.Wait(frames, 750);
            }
        }
    }

    sealed class Peer {
        public TcpClient client;
        public readonly Outbox outgoing = new Outbox();
        public int closed;
    }
    readonly ConcurrentDictionary<int, Peer> peers = new ConcurrentDictionary<int, Peer>();
    public readonly ConcurrentQueue<Event> events = new ConcurrentQueue<Event>();
    TcpListener listener;
    volatile bool running = true;
    int nextId; string roomKey="";readonly object admission=new object();
    readonly HashSet<TcpClient> connecting = new HashSet<TcpClient>();
    readonly HashSet<TcpClient> reserved = new HashSet<TcpClient>();
    public void Host(int port,string key="") {
        roomKey=key;
        listener = new TcpListener(IPAddress.Any, port); listener.Start(3);
        new Thread(() => {
            try { while (running) {
                var c = listener.AcceptTcpClient();
                lock (admission) {
                    if (!running || peers.Count>=3 || connecting.Count>=8) { c.Close(); continue; }
                    connecting.Add(c);
                }
                ThreadPool.QueueUserWorkItem(_=>{
                    try {
                        if(roomKey.Length>0){
                            c.ReceiveTimeout=4000;var stream=c.GetStream();string expected="KAOS1:"+roomKey;
                            for(int i=0;i<expected.Length;i++)if(stream.ReadByte()!=expected[i]){c.Close();return;}
                            if(stream.ReadByte()!=10){c.Close();return;}
                        }
                        lock(admission){
                            if(!running||peers.Count+reserved.Count>=3){c.Close();return;}
                            reserved.Add(c);
                        }
                        if(roomKey.Length>0){var ack=System.Text.Encoding.ASCII.GetBytes("OK\n");c.SendTimeout=4000;var stream=c.GetStream();stream.Write(ack,0,ack.Length);}
                        Attach(c,Interlocked.Increment(ref nextId));
                    }catch{c.Close();}finally{lock(admission){reserved.Remove(c);connecting.Remove(c);}}
                });
            }} catch (Exception e) { if (running) events.Enqueue(new Event { peer = -1, data = "!error " + e.Message }); }
        }) { IsBackground = true }.Start();
    }
    public void Join(string address, int port,string key="") {
        new Thread(() => { var c = new TcpClient(); try {
            lock (admission) {
                if (!running) { c.Close(); return; }
                connecting.Add(c);
            }
            var task = c.ConnectAsync(address, port);
            if (!task.Wait(5000)) { c.Close(); throw new IOException("Baglanti zaman asimi"); }
            if (!running) { c.Close(); return; }if(key.Length>0){var hello=System.Text.Encoding.ASCII.GetBytes("KAOS1:"+key+"\n");c.SendTimeout=4000;c.ReceiveTimeout=5000;var stream=c.GetStream();stream.Write(hello,0,hello.Length);if(stream.ReadByte()!=79||stream.ReadByte()!=75||stream.ReadByte()!=10){c.Close();throw new IOException("Oda kodu gecersiz veya oda kapanmis");}} Attach(c, 0);
        } catch(Exception e) { c.Close(); if(running)events.Enqueue(new Event {peer = -1, data = "!error " + e.GetBaseException().Message}); }
        finally { lock (admission) connecting.Remove(c); }
        }) { IsBackground = true }.Start();
    }
    void Attach(TcpClient c, int id) {
        c.NoDelay = true; c.SendTimeout = 150; c.ReceiveTimeout = 15000;
        var p = new Peer { client = c };
        lock (admission) {
            if (!running) { c.Close(); return; }
            reserved.Remove(c); connecting.Remove(c);
            peers[id] = p; events.Enqueue(new Event {peer = id, data = "!connected"});
        }
        new Thread(() => WriteLoop(id, p)) { IsBackground = true }.Start();
        new Thread(() => { try {
            using (var reader = new StreamReader(c.GetStream())) { while (running) {
                // Bound each incoming frame before handing it to the JSON parser.
                var chars = new System.Text.StringBuilder(); int ch;
                while ((ch = reader.Read()) != -1 && ch != '\n') { if (chars.Length >= 32768) throw new IOException("Frame too large"); if (ch != '\r') chars.Append((char)ch); }
                if (ch == -1) break;
                events.Enqueue(new Event {peer = id, data = chars.ToString(), arrivedAt = MonotonicTime});
                if (events.Count > 2048) throw new IOException("Input flood");
            }}
        } catch {} finally { EndPeer(id, p); }
        }) { IsBackground = true }.Start();
    }
    void WriteLoop(int id, Peer p) {
        try {
            var stream = p.client.GetStream();
            // Leave the read side alive until the receiver consumes a final
            // control frame (lobby rejection) and observes end-of-stream.
            using (var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false), 4096, true)) {
                writer.AutoFlush = true;
                while (p.outgoing.Read(out var frame)) writer.WriteLine(frame);
                if (!p.outgoing.Aborted) {
                    p.client.Client?.Shutdown(SocketShutdown.Send);
                    p.outgoing.WaitForPeerClose();
                }
            }
        } catch (IOException) {} catch (SocketException) {} catch (ObjectDisposedException) {}
          catch (InvalidOperationException) {}
        finally { EndPeer(id, p); }
    }
    void EndPeer(int id, Peer p) {
        if (Interlocked.Exchange(ref p.closed, 1) != 0) return;
        p.outgoing.Finish(false);
        p.client.Close();
        peers.TryRemove(id, out _);
        events.Enqueue(new Event {peer = id, data = "!disconnected"});
    }
    public void Send(int id, string frame) {
        if (peers.TryGetValue(id, out var p)) p.outgoing.Enqueue(frame, false);
    }
    public void SendSnapshot(int id, string frame) {
        if (peers.TryGetValue(id, out var p)) p.outgoing.Enqueue(frame, true);
    }
    public void Broadcast(string json) { foreach (var id in peers.Keys) Send(id, json); }
    public void Disconnect(int id) { if (peers.TryGetValue(id, out var p)) p.outgoing.Finish(true); }
    public void Dispose() {
        lock(admission) {
            running = false;
            listener?.Stop();
            foreach (var c in connecting) c.Close();
            connecting.Clear();reserved.Clear();
            foreach (var pair in peers) EndPeer(pair.Key, pair.Value);
        }
    }
}
