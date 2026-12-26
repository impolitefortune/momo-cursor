using System;
using System.IO;
using System.Media;
using System.Reflection;

namespace Momo {
    // Short CC0 recordings. Sources, timestamps and edits are listed in README.md.
    // Volume is adjusted on a private copy of each sample, never on a mixer device.
    internal sealed class Voices : IDisposable {
        public static readonly string[] Names={"软喵","短咪","咕噜","清亮"};
        public static readonly string[] Files={"soft.wav","mew.wav","trill.wav","bright.wav"};
        SoundPlayer player;
        MemoryStream sample;
        int loaded=-1,level;
        public static byte[] Wave(int index,int volume){
            using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(Files[index])){
                if(input==null)throw new FileNotFoundException(Files[index]);
                using(var reader=new BinaryReader(input)){
                    var wav=reader.ReadBytes((int)input.Length);
                    if(wav.Length<=44 || BitConverter.ToInt16(wav,34)!=16 || BitConverter.ToInt32(wav,36)!=0x61746164)
                        throw new InvalidDataException(Files[index]);
                    double gain=Math.Max(0,Math.Min(100,volume))*.01;
                    for(int j=44;j<wav.Length-1;j+=2){
                        short pcm=(short)Math.Round(BitConverter.ToInt16(wav,j)*gain);
                        wav[j]=(byte)(pcm&255);wav[j+1]=(byte)(pcm>>8);
                    }
                    return wav;
                }
            }
        }
        public void Play(int index,int volume){
            if(volume==0){Stop();return;}
            if(player==null||loaded!=index||level!=volume){
                Dispose();
                sample=new MemoryStream(Wave(index,volume),false);
                player=new SoundPlayer(sample);player.Load();
                loaded=index;level=volume;
            }
            player.Play();
        }
        public void Stop(){ if(player!=null)player.Stop(); }
        public void Dispose(){
            if(player!=null){player.Stop();player.Dispose();player=null;}
            if(sample!=null){sample.Dispose();sample=null;}
        }
    }
}
