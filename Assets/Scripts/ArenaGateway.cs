#pragma warning disable SYSLIB0014
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Xml;

// Temporary IGD mapping; game simulation and TCP listener remain on the host PC.
public sealed class ArenaGateway : IDisposable {
    public struct Result {public string address,message;public int port;}
    public readonly ConcurrentQueue<Result> results=new ConcurrentQueue<Result>();
    readonly ManualResetEvent stop=new ManualResetEvent(false);volatile bool disposed;
    Uri control;string service,local;int mappedPort,internalPort;
    public void Begin(string address,int port){local=address;internalPort=port;new Thread(Run){IsBackground=true}.Start();}
    void Run(){try{
        Discover();if(control==null)throw new IOException("Modem otomatik internet baglantisini desteklemedi. Ayni ag kodu kullanilabilir.");
        var info=Soap("GetExternalIPAddress","");string external=Value(info,"NewExternalIPAddress");
        if(!ArenaRoomCode.PublicAddress(external))throw new IOException("Modem genel internet adresi vermiyor (CGNAT/cift NAT). Bu agda dogrudan internet odasi acilamadi.");
        var random=new Random();Exception last=null;
        for(int attempt=0;attempt<5&&!disposed;attempt++){
            int candidate=random.Next(20000,60000);
            try{Map(candidate);mappedPort=candidate;last=null;break;}catch(Exception e){last=e;}
        }
        if(mappedPort==0)throw new IOException("Modem baglanti izni vermedi. Ayni ag kodu kullanilabilir.",last);
        if(disposed){Remove();return;}
        results.Enqueue(new Result{address=external,port=mappedPort,message="Modem internet baglantisini acti. Dis ag testi bekleniyor."});
        while(!stop.WaitOne(TimeSpan.FromMinutes(20))){try{Map(mappedPort);}catch{results.Enqueue(new Result{message="Modem baglanti izni yenilenemedi. Odayi yeniden kurun."});break;}}
        Remove();
    }catch(Exception e){if(!disposed)results.Enqueue(new Result{message=e.Message});}finally{Remove();}}
    void Discover(){
        if(!IPAddress.TryParse(local,out var ip)||IPAddress.IsLoopback(ip))return;
        using(var udp=new UdpClient(new IPEndPoint(ip,0))){udp.Client.ReceiveTimeout=550;
            var query=Encoding.ASCII.GetBytes("M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: urn:schemas-upnp-org:device:InternetGatewayDevice:1\r\n\r\n");
            udp.Send(query,query.Length,new IPEndPoint(IPAddress.Parse("239.255.255.250"),1900));
            var deadline=DateTime.UtcNow.AddSeconds(4);
            while(!disposed&&DateTime.UtcNow<deadline){try{
                var from=new IPEndPoint(IPAddress.Any,0);string response=Encoding.ASCII.GetString(udp.Receive(ref from));Uri location=null;
                foreach(string line in response.Split('\n'))if(line.Trim().StartsWith("LOCATION:",StringComparison.OrdinalIgnoreCase))Uri.TryCreate(line.Substring(line.IndexOf(':')+1).Trim(),UriKind.Absolute,out location);
                if(location==null||location.Scheme!="http"||location.Host!=from.Address.ToString())continue;
                var doc=ReadXml(Get(location));var nodes=doc.GetElementsByTagName("service","*");
                foreach(XmlNode n in nodes){string type=Child(n,"serviceType");if(!type.StartsWith("urn:schemas-upnp-org:service:WANIPConnection:")&&!type.StartsWith("urn:schemas-upnp-org:service:WANPPPConnection:"))continue;
                    string baseUrl=Value(doc,"URLBase");var baseUri=string.IsNullOrEmpty(baseUrl)?location:new Uri(baseUrl);
                    var candidate=new Uri(baseUri,Child(n,"controlURL"));if(candidate.Scheme!="http"||candidate.Host!=location.Host)continue;control=candidate;service=type;return;
                }
            }catch(SocketException){}catch(WebException){}catch(XmlException){}}
        }
    }
    void Map(int port){Soap("AddPortMapping","<NewRemoteHost></NewRemoteHost><NewExternalPort>"+port+"</NewExternalPort><NewProtocol>TCP</NewProtocol><NewInternalPort>"+internalPort+"</NewInternalPort><NewInternalClient>"+local+"</NewInternalClient><NewEnabled>1</NewEnabled><NewPortMappingDescription>KaosArenaTest</NewPortMappingDescription><NewLeaseDuration>3600</NewLeaseDuration>");}
    void Remove(){int port=Interlocked.Exchange(ref mappedPort,0);if(port==0)return;try{Soap("DeletePortMapping","<NewRemoteHost></NewRemoteHost><NewExternalPort>"+port+"</NewExternalPort><NewProtocol>TCP</NewProtocol>");}catch{}}
    XmlDocument Soap(string action,string args){
        byte[] bytes=Encoding.UTF8.GetBytes("<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><u:"+action+" xmlns:u=\""+service+"\">"+args+"</u:"+action+"></s:Body></s:Envelope>");
        var req=(HttpWebRequest)WebRequest.Create(control);req.Proxy=null;req.Timeout=2500;req.ReadWriteTimeout=2500;req.Method="POST";req.ContentType="text/xml; charset=utf-8";req.Headers["SOAPAction"]="\""+service+"#"+action+"\"";req.ContentLength=bytes.Length;
        using(var stream=req.GetRequestStream())stream.Write(bytes,0,bytes.Length);using(var response=req.GetResponse())using(var reader=new StreamReader(response.GetResponseStream()))return ReadXml(reader.ReadToEnd());
    }
    static string Get(Uri uri){var req=(HttpWebRequest)WebRequest.Create(uri);req.Proxy=null;req.Timeout=2500;req.ReadWriteTimeout=2500;using(var response=req.GetResponse())using(var reader=new StreamReader(response.GetResponseStream()))return reader.ReadToEnd();}
    static XmlDocument ReadXml(string xml){var doc=new XmlDocument{XmlResolver=null};using(var reader=XmlReader.Create(new StringReader(xml),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1024*1024}))doc.Load(reader);return doc;}
    static string Value(XmlDocument doc,string name){var n=doc.GetElementsByTagName(name,"*");return n.Count==0?"":n[0].InnerText.Trim();}
    static string Child(XmlNode n,string name){foreach(XmlNode c in n.ChildNodes)if(c.LocalName==name)return c.InnerText.Trim();return "";}
    public void Dispose(){disposed=true;stop.Set();}
}
