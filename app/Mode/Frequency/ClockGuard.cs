using System.IO.MemoryMappedFiles;
using System.Text;
using System.Text.RegularExpressions;

namespace GHelper.Mode.Frequency;

    internal sealed class ClockSample
    {
        public long Stamp;
        public double MHz;
        public int Count;
        public string Note="HWiNFO unavailable";
        public static ClockSample Missing(string why) { return new ClockSample { Note=why }; }
        private static readonly Regex Core=new Regex(@"^(?:(?:P|E|LP E)[- ]?)?Core\s*#?\s*\d+(?:\s+T\d+)?\s+(?:Clock|Takt)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        private static string TextAt(MemoryMappedViewAccessor m,long pos,int size)
        {
            byte[] buf=new byte[size]; m.ReadArray(pos,buf,0,size);
            int n=Array.IndexOf(buf,(byte)0);
            return Encoding.ASCII.GetString(buf,0,n<0?size:n).Trim();
        }
        public static ClockSample Read()
        {
            try
            {
                using(var map=MemoryMappedFile.OpenExisting(@"Global\HWiNFO_SENS_SM2",MemoryMappedFileRights.Read))
                using(var m=map.CreateViewAccessor(0,0,MemoryMappedFileAccess.Read)) return Decode(m);
            }
            catch(FileNotFoundException) { return Missing("HWiNFO sharing off"); }
            catch(UnauthorizedAccessException) { return Missing("HWiNFO access denied"); }
            catch(Exception e) { return Missing("HWiNFO "+e.GetType().Name); }
        }
        public static ClockSample Decode(MemoryMappedViewAccessor m)
        {
            if(m.Capacity<44) return Missing("HWiNFO short header");
            uint sig=m.ReadUInt32(0);
            if(sig!=0x48576953 && sig!=0x53695748) return Missing("HWiNFO inactive");
            long stamp=m.ReadInt64(12);
            long so=m.ReadUInt32(20),ss=m.ReadUInt32(24),sn=m.ReadUInt32(28);
            long ro=m.ReadUInt32(32),rs=m.ReadUInt32(36),rn=m.ReadUInt32(40);
            if(stamp<=0 || so<44 || ro<44 || ss<264 || rs<316 || sn>2048 || rn>32768 ||
               so+ss*sn>m.Capacity || ro+rs*rn>m.Capacity) return Missing("HWiNFO invalid data");
            ClockSample result=new ClockSample { Stamp=stamp };
            for(long i=0;i<rn;i++)
            {
                long pos=ro+i*rs;
                if(m.ReadUInt32(pos)!=6 || TextAt(m,pos+268,16)!="MHz") continue;
                uint group=m.ReadUInt32(pos+4);
                if(group>=sn || !TextAt(m,so+group*ss+8,128).StartsWith("CPU [#0]",StringComparison.OrdinalIgnoreCase)) continue;
                if(!Core.IsMatch(TextAt(m,pos+12,128)) && !Core.IsMatch(TextAt(m,pos+140,128))) continue;
                double clock=m.ReadDouble(pos+284);
                if(!(clock>0 && clock<9000)) continue;
                result.MHz=Math.Max(result.MHz,clock); result.Count++;
            }
            if(stamp!=m.ReadInt64(12) || m.ReadUInt32(0)!=sig) return Missing("HWiNFO refreshing");
            if(result.Count==0) return Missing("HWiNFO no core clocks");
            result.Note="HWiNFO "+Math.Round(result.MHz)+" MHz ("+result.Count+" cores)";
            return result;
        }
    }

    internal sealed class LimitGuard
    {
        private int misses, highs, attempts;
        private long lastStamp;
        private double nextAllowed, lastFresh=-1, goodSince=-1;
        public string State="Waiting for profile";
        public bool Stale;
        public void Reset()
        {
            misses=highs=attempts=0; lastStamp=0; lastFresh=goodSince=-1; nextAllowed=0; Stale=false;
        }
        public void Written(double now,bool repair)
        {
            misses=highs=0; goodSince=-1;
            if(repair) attempts=Math.Min(5,attempts+1); else attempts=0;
            nextAllowed=now+(repair?Math.Min(120,10*(1<<(attempts-1))):5);
        }
        public string Check(double now,bool mismatch,uint a,uint b,ClockSample sample)
        {
            misses=mismatch?Math.Min(2,misses+1):0;
            bool shared=a>0 && a==b;
            bool fresh=sample.Count>0 && sample.Stamp>lastStamp;
            if(sample.Count==0 || sample.Stamp<lastStamp || (lastFresh>=0 && now-lastFresh>10)) highs=0;
            if(fresh)
            {
                lastFresh=now;
                highs=shared && sample.MHz>a+150.0?Math.Min(3,highs+1):0;
            }
            if(sample.Count>0) lastStamp=sample.Stamp;
            Stale=sample.Count>0 && (lastFresh<0 || now-lastFresh>10);
            if(!shared || Stale) highs=0;
            string why=misses>=2?"WINDOWS":highs>=3 && fresh?"CLOCK":null;
            if(!mismatch && highs==0 && (sample.Count==0 || (!Stale && sample.MHz<=a+150.0)))
            {
                if(goodSince<0) goodSince=now;
                if(now-goodSince>60) attempts=0;
            }
            else goodSince=-1;
            State=mismatch?"Plan mismatch "+misses+"/2":highs>0?"Above limit "+highs+"/3":
                !shared?"Plan only":sample.Count==0 || Stale?"Plan only":"Monitoring";
            if(now<nextAllowed)
            {
                if(misses>=2 || highs>=3) State="Retry in "+Math.Ceiling(nextAllowed-now)+" s";
                return null;
            }
            return why;
        }
    }
