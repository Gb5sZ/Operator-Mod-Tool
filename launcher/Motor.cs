// Motor do Brasil EB: monta os arquivos do mod a partir do jogo da propria pessoa.
// SPDX-License-Identifier: GPL-3.0-or-later
using System; using System.IO; using System.IO.Compression; using System.Security.Cryptography; using System.Text;
namespace OperatorModTool { public static class Motor {
  public static string Sha(string p){ using(var s=SHA256.Create()) using(var f=File.OpenRead(p)) return BitConverter.ToString(s.ComputeHash(f)).Replace("-","").ToLower(); }
  static uint B4(byte[] d,int o){ return ((uint)d[o]<<24)|((uint)d[o+1]<<16)|((uint)d[o+2]<<8)|d[o+3]; }
  static long B8(byte[] d,int o){ return ((long)B4(d,o)<<32)|B4(d,o+4); }
  static void Lz4(byte[] s,int i,int n,byte[] d,int o,int m){
    int e=i+n, fim=o+m;
    while(i<e){ int t=s[i++]; int l=t>>4; if(l==15){ int b; do{ b=s[i++]; l+=b; }while(b==255); }
      Buffer.BlockCopy(s,i,d,o,l); i+=l; o+=l; if(i>=e) break;
      int off=s[i]|(s[i+1]<<8); i+=2; int k=t&15; if(k==15){ int b; do{ b=s[i++]; k+=b; }while(b==255); } k+=4;
      int r=o-off; for(int q=0;q<k;q++) d[o+q]=d[r+q]; o+=k; }
    if(o!=fim) throw new Exception("bloco LZ4 invalido");
  }
  // conteudo descomprimido de um pacote UnityFS do jogo da propria pessoa
  public static byte[] Pacote(byte[] d){
    int c=(int)B4(d,0x20), u=(int)B4(d,0x24); byte[] inf=new byte[u]; Lz4(d,0x30,c,inf,0,u); long bas=(0x30+c+15)&~15; int n=(int)B4(inf,16), o=20; long tot=0;
    for(int i=0;i<n;i++) tot+=B4(inf,20+18*i);
    byte[] r=new byte[tot]; int w=0;
    for(int i=0;i<n;i++,o+=18){ int us=(int)B4(inf,o), cs=(int)B4(inf,o+4), f=(inf[o+8]<<8)|inf[o+9]; int at=(int)(bas+B8(inf,o+10)); if((f&63)==0) Buffer.BlockCopy(d,at,r,w,us); else Lz4(d,at,cs,r,w,us); w+=us; }
    return r;
  }
  public static byte[] Fonte(string p,string modo){ byte[] d=File.ReadAllBytes(p); return modo=="pacote"?Pacote(d):d; }
  static uint H(byte[] d,int o){ ulong a=BitConverter.ToUInt64(d,o), b=BitConverter.ToUInt64(d,o+8); return (uint)((a*0x9E3779B97F4A7C15UL ^ (b*0xC2B2AE3D27D4EB4FUL+(a>>29)))>>41); }
  public static void Codifica(byte[] s,byte[] d,string sai){
    int[] t=new int[1<<23]; for(int i=0;i+16<=s.Length;i+=8) { uint h=H(s,i); if(t[h]==0) t[h]=i+1; }
    using(var f=File.Create(sai)) using(var z=new DeflateStream(f,CompressionLevel.Optimal)) using(var w=new BinaryWriter(z)){
      w.Write(d.Length); int lit=0,p=0; long desl=0; 
      while(p+16<=d.Length){ int m=-1; long q=p+desl; if(q>=0&&q+16<=s.Length&&Ig(s,(int)q,d,p)) m=(int)q; else { int c=t[H(d,p)]-1; if(c>=0&&Ig(s,c,d,p)) m=c; }
        if(m<0){ p++; continue; }
        int a=p,b=m; while(a>lit&&b>0&&s[b-1]==d[a-1]){a--;b--;} int e=p+16,g=m+16; while(e<d.Length&&g<s.Length&&s[g]==d[e]){e++;g++;}
        if(e-a<24){ p++; continue; }
        w.Write(a-lit); w.Write(d,lit,a-lit); w.Write(b); w.Write(e-a); desl=(long)b-a; p=lit=e; }
      w.Write(d.Length-lit); w.Write(d,lit,d.Length-lit); w.Write(0); w.Write(0); }
  }
  static bool Ig(byte[] s,int a,byte[] d,int b){ return BitConverter.ToUInt64(s,a)==BitConverter.ToUInt64(d,b)&&BitConverter.ToUInt64(s,a+8)==BitConverter.ToUInt64(d,b+8); }
  public static void Aplica(string fonte,string modo,string dif,string sai){
    byte[] s=Fonte(fonte,modo);
    using(var f=File.OpenRead(dif)) using(var z=new DeflateStream(f,CompressionMode.Decompress)) using(var r=new BinaryReader(z)){
      int n=r.ReadInt32(); byte[] d=new byte[n]; int o=0;
      while(o<n){ int l=r.ReadInt32(); int q=0; while(q<l){ int k=r.Read(d,o+q,l-q); if(k<=0) throw new Exception("arquivo de dados incompleto"); q+=k; } o+=l; int c=r.ReadInt32(), m=r.ReadInt32(); Buffer.BlockCopy(s,c,d,o,m); o+=m; }
      File.WriteAllBytes(sai,d); }
  }
}
}
