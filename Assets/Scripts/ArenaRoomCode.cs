using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;

// Self-contained invite; no central game server. The endpoint still needs a routable network path.
public static class ArenaRoomCode {
    const string Alphabet="ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public struct Invite {public string address,key;public int port;}
    public static string NewKey(){var b=new byte[6];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);return BitConverter.ToString(b).Replace("-","");}
    public static string Create(string address,int port,string key){
        if(!IPAddress.TryParse(address,out var ip)||ip.AddressFamily!=AddressFamily.InterNetwork||port<1||port>65535||key==null||key.Length!=12)throw new ArgumentException("Gecersiz oda adresi");
        var b=new byte[15];b[0]=1;Array.Copy(ip.GetAddressBytes(),0,b,1,4);b[5]=(byte)(port>>8);b[6]=(byte)port;
        for(int i=0;i<6;i++)b[7+i]=Convert.ToByte(key.Substring(i*2,2),16);
        ushort crc=Checksum(b,13);b[13]=(byte)(crc>>8);b[14]=(byte)crc;
        var text=new System.Text.StringBuilder("KA-");int value=0,bits=0,characters=0;
        foreach(byte x in b){value=(value<<8)|x;bits+=8;while(bits>=5){bits-=5;if(characters>0&&characters%6==0)text.Append('-');text.Append(Alphabet[(value>>bits)&31]);characters++;}}
        return text.ToString();
    }
    public static bool TryParse(string code,out Invite invite){
        invite=default(Invite);if(code==null)return false;code=code.Trim().ToUpperInvariant().Replace("-","").Replace(" ","");if(!code.StartsWith("KA")||code.Length!=26)return false;
        var b=new byte[15];int value=0,bits=0,index=0;for(int i=2;i<code.Length;i++){int n=Alphabet.IndexOf(code[i]);if(n<0)return false;value=(value<<5)|n;bits+=5;if(bits>=8){bits-=8;b[index++]=(byte)(value>>bits);}}
        if(b[0]!=1||Checksum(b,13)!=((b[13]<<8)|b[14]))return false;
        int port=(b[5]<<8)|b[6];if(port==0)return false;
        invite.address=new IPAddress(new[]{b[1],b[2],b[3],b[4]}).ToString();invite.port=port;invite.key=BitConverter.ToString(b,7,6).Replace("-","");return true;
    }
    static ushort Checksum(byte[] b,int length){ushort crc=0xffff;for(int i=0;i<length;i++){crc^=(ushort)(b[i]<<8);for(int j=0;j<8;j++)crc=(ushort)((crc&0x8000)!=0?(crc<<1)^0x1021:crc<<1);}return crc;}
    public static bool PublicAddress(string address){if(!IPAddress.TryParse(address,out var ip)||ip.AddressFamily!=AddressFamily.InterNetwork)return false;var b=ip.GetAddressBytes();return !(b[0]==0||b[0]==10||b[0]==127||b[0]>=224||(b[0]==169&&b[1]==254)||(b[0]==172&&b[1]>=16&&b[1]<=31)||(b[0]==192&&b[1]==168)||(b[0]==100&&b[1]>=64&&b[1]<=127));}
    public static string LocalAddress(){
        try{foreach(var n in NetworkInterface.GetAllNetworkInterfaces()){if(n.OperationalStatus!=OperationalStatus.Up||n.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;var p=n.GetIPProperties();if(p.GatewayAddresses.Count==0)continue;foreach(var a in p.UnicastAddresses)if(a.Address.AddressFamily==AddressFamily.InterNetwork&&!IPAddress.IsLoopback(a.Address))return a.Address.ToString();}}catch{}
        return "127.0.0.1";
    }
}
