using System;
using System.Diagnostics;
using System.Threading;
using System.Net;
using System.Net.Sockets;
class RoomTest {
 static void Assert(bool ok,string text){if(!ok)throw new Exception(text);Console.WriteLine("PASS: "+text);}
 static bool Wait(Func<bool> condition,int timeout=6000){var watch=Stopwatch.StartNew();while(watch.ElapsedMilliseconds<timeout){if(condition())return true;Thread.Sleep(10);}return false;}
 static void Main(){
  CheckOutbox();
  string key=ArenaRoomCode.NewKey();for(int i=0;i<1000;i++){var ip="192.168."+(i%255)+"."+(1+i%254);string k=ArenaRoomCode.NewKey();string code=ArenaRoomCode.Create(ip,1+i*61,k);AssertQuiet(ArenaRoomCode.TryParse(code.ToLowerInvariant(),out var invite)&&invite.address==ip&&invite.port==1+i*61&&invite.key==k);for(int n=3;n<code.Length;n++){if(code[n]=='-')continue;var chars=code.ToCharArray();chars[n]=chars[n]=='A'?'B':'A';AssertQuiet(!ArenaRoomCode.TryParse(new string(chars),out _));}}
  Assert(true,"1000 invite round trips and all single-character corruption checks");
  Assert(!ArenaRoomCode.PublicAddress("100.64.0.1")&&!ArenaRoomCode.PublicAddress("10.1.2.3")&&!ArenaRoomCode.PublicAddress("172.20.1.2")&&ArenaRoomCode.PublicAddress("8.8.8.8"),"CGNAT and private address detection");
  var probe=new TcpListener(IPAddress.Loopback,0);probe.Start();int port=((IPEndPoint)probe.LocalEndpoint).Port;probe.Stop();
  using(var host=new ArenaWire())using(var wrong=new ArenaWire()){
   host.Host(port,key);wrong.Join("127.0.0.1",port,ArenaRoomCode.NewKey());
   Assert(Wait(()=>{while(wrong.events.TryDequeue(out var e)){Console.WriteLine("REJECT: "+e.data);if(e.data.StartsWith("!error")&&!e.data.Contains("izin"))return true;}return false;}),"Wrong-room code rejected before world-state attachment");
   int count=0;while(host.events.TryDequeue(out var e))if(e.data=="!connected")count++;Assert(count==0,"Invalid invite occupies no lobby slot");
   var clients=new[]{new ArenaWire(),new ArenaWire(),new ArenaWire()};try{
    for(int i=0;i<3;i++){string code=ArenaRoomCode.Create("127.0.0.1",port,key);ArenaRoomCode.TryParse(code,out var invite);clients[i].Join(invite.address,invite.port,invite.key);}
    int connectedClients=0;
    Assert(Wait(()=>{while(host.events.TryDequeue(out var e)){Console.WriteLine("HOST "+e.data);if(e.data=="!connected")count++;}for(int j=0;j<clients.Length;j++){while(clients[j].events.TryDequeue(out var ce)){Console.WriteLine("CLIENT "+j+" "+ce.data);if(ce.data=="!connected")connectedClients++;}}return count==3&&connectedClients==3;}),"One host accepts three room-code clients");
    int[] peerIds = new int[3];
    for(int i=0;i<3;i++)clients[i].Send(0,"INPUT-"+i);int streams=0;Assert(Wait(()=>{while(host.events.TryDequeue(out var e))if(e.data.StartsWith("INPUT-")){peerIds[int.Parse(e.data.Substring(6))]=e.peer;streams++;}return streams==3;}),"First input frame survives room handshake");
    host.Broadcast("STATE-BEACH-15");for(int i=0;i<3;i++){int slot=i;Assert(Wait(()=>{while(clients[slot].events.TryDequeue(out var e))if(e.data=="STATE-BEACH-15")return true;return false;}),"Client "+i+" receives host world state");}
    for(int n=0;n<40;n++){host.Send(peerIds[0],"control-"+n);host.SendSnapshot(peerIds[0],"snapshot-"+n);}
    int controls=0,lastSnapshot=-1;
    Assert(Wait(()=>{while(clients[0].events.TryDequeue(out var e)){
      if(e.data.StartsWith("control-")){if(e.data!="control-"+controls)throw new Exception("Reliable command reordered");controls++;}
      if(e.data.StartsWith("snapshot-")){int n=int.Parse(e.data.Substring(9));if(n<=lastSnapshot||n>=controls)throw new Exception("Snapshot reordered");lastSnapshot=n;}
    }return controls==40&&lastSnapshot==39;}),"Back-to-back reliable frames arrive in order with the latest snapshot");
    host.Send(peerIds[0],"!rejected");host.Disconnect(peerIds[0]);
    bool rejected=false;
    Assert(Wait(()=>{while(clients[0].events.TryDequeue(out var e)){if(e.data=="!rejected")rejected=true;if(e.data=="!disconnected"){if(!rejected)throw new Exception("Connection closed before rejection");return true;}}return false;}),"Lobby rejection arrives before disconnect");
    Assert(Wait(()=>{while(host.events.TryDequeue(out var e))if(e.peer==peerIds[0]&&e.data=="!disconnected")return true;return false;}),"Rejected peer releases its slot");
    clients[0].Dispose();clients[0]=new ArenaWire();clients[0].Join("127.0.0.1",port,key);
    Assert(Wait(()=>{while(clients[0].events.TryDequeue(out var e))if(e.data=="!connected")return true;return false;}),"Another player can join the freed slot");
    host.Dispose();for(int i=0;i<3;i++){int slot=i;Assert(Wait(()=>{while(clients[slot].events.TryDequeue(out var e))if(e.data=="!disconnected")return true;return false;}),"Client "+i+" detects host exit");}
   }finally{foreach(var c in clients)c.Dispose();}
  }
 }
 static void CheckOutbox() {
  var queue = new ArenaWire.Outbox();
  for(int n=0;n<60;n++){queue.Enqueue("cmd-"+n,false);queue.Enqueue("pose-"+n,true);}
  queue.Enqueue("!rejected",false);queue.Finish(true);
  for(int n=0;n<60;n++){if(!queue.Read(out var cmd)||cmd!="cmd-"+n)throw new Exception("Reliable frame missing: "+n);}
  Assert(queue.Read(out var pose)&&pose=="pose-59"&&queue.Read(out var last)&&last=="!rejected"&&!queue.Read(out _),
   "Stalled writer retains exactly one latest snapshot and every ordered control");
 }
 static void AssertQuiet(bool ok){if(!ok)throw new Exception("Invite codec regression");}
}
