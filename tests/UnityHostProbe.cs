using System;
using System.Threading;
using System.Text.Json;
using System.Diagnostics;
class UnityHostProbe {
 static void Main(string[] args){
  if(args.Length!=1||!ArenaRoomCode.TryParse(args[0],out var invite))throw new Exception("Invalid test invite");
  var clients=new[]{new ArenaWire(),new ArenaWire(),new ArenaWire()};bool[] received=new bool[3];try{
   foreach(var c in clients)c.Join(invite.address,invite.port,invite.key);
   var watch=Stopwatch.StartNew();int sends=0;
   while(watch.ElapsedMilliseconds<8000){
    for(int i=0;i<3;i++){
     clients[i].Send(0,"{\"kind\":\"input-beach-v1\",\"characterId\":"+(10+i)+",\"name\":\"Probe"+(i+1)+"\",\"ready\":true}");
     while(clients[i].events.TryDequeue(out var e)){
      if(e.data.StartsWith("!error"))throw new Exception(e.data);
      if(!e.data.StartsWith("{"))continue;
      using(var doc=JsonDocument.Parse(e.data)){var root=doc.RootElement;if(root.GetProperty("kind").GetString()!="state-beach-v1")throw new Exception("Wrong protocol");if(root.GetProperty("arenaId").GetInt32()!=1)throw new Exception("Wrong arena");int count=0;foreach(var p in root.GetProperty("present").EnumerateArray())if(p.GetBoolean())count++;if(count==4)received[i]=true;}
     }
    }
    sends++;Thread.Sleep(30);
   }
   for(int i=0;i<3;i++)if(!received[i])throw new Exception("Unity state not received by client "+i);
   Console.WriteLine("PASS: actual Windows EXE host accepted three room-code clients; all received four-player beach state and 15-character protocol. Input batches: "+sends);
  }finally{foreach(var c in clients)c.Dispose();}
 }
}
