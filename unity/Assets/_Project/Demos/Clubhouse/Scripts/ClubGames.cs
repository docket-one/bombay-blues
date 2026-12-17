using System;
namespace CardboardXR.Clubhouse
{
    public sealed class TableRound
    {
        readonly int[] pattern;
        bool failed;
        public int Length => pattern.Length;
        public int Progress { get; private set; }
        public int Score => Progress;
        public bool Finished => failed || Progress == Length;
        public int At(int i) => pattern[i];
        public TableRound(uint seed, bool deep)
        {
            pattern = new int[deep ? 9 : 6];
            if (seed == 0) seed = 1;
            for (int i=0;i<Length;i++)
            {
                int next=(int)(Next(ref seed)%4u);
                if(i>0 && next==pattern[i-1]) next=(next+1+(int)(Next(ref seed)%3u))%4;
                pattern[i]=next;
            }
        }
        internal static uint Next(ref uint s)
        {
            unchecked { s ^= s << 13; s ^= s >> 17; s ^= s << 5; }
            return s;
        }
        public bool Submit(int pad)
        {
            if(Finished || pad<0 || pad>=4) return false;
            if(pad!=pattern[Progress]) { failed=true; return false; }
            Progress++; return true;
        }
    }
    public sealed class QuizRound
    {
        // The first option is always the answer in the source. The round permutes it before display.
        static readonly string[][] bank = {
            new[]{"Which sea borders Mumbai?","Arabian Sea","Baltic Sea","Red Sea","Andaman Sea"},
            new[]{"The Gateway of India faces which area?","Mumbai Harbour","Sanjay Gandhi Park","Pune Station","Powai Lake"},
            new[]{"What city's local trains connect Churchgate?","Mumbai","Chennai","Lucknow","Jaipur"},
            new[]{"Which place is nicknamed the Queen's Necklace?","Marine Drive","Bandra Fort","Sion Hill","Colaba Market"},
            new[]{"Which language is Maharashtra's official language?","Marathi","Tamil","Telugu","Odia"},
            new[]{"What is often carried by a Mumbai dabbawala?","Lunchbox","Surfboard","Sewing table","Garden hose"},
            new[]{"What commonly accompanies a vada in vada pav?","A bread roll","Rice paper","A waffle cone","A rice cake"},
            new[]{"Which coastal city was formerly called Bombay?","Mumbai","Goa","Karachi","Surat"},
            new[]{"What is an auto-rickshaw best described as?","Three-wheeled taxi","Mountain tram","Ferry boat","Metro coach"},
            new[]{"The local term 'pav' refers to what?","Bread roll","Coconut water","Spice grinder","Stone bench"},
            new[]{"Which season frequently brings Mumbai heavy rain?","Monsoon","Midwinter","Dry summer","Early spring"},
            new[]{"Which local sea promenade is famously curved?","Marine Drive","Crawford Market","Powai Road","Churchgate subway"}
        };
        readonly int[] draw=new int[5];
        readonly int[,] options=new int[5,4];
        int index;
        public int Score {get; private set;}
        public int Number=>index+1;
        public bool Finished=>index==draw.Length;
        public int CurrentId=>Finished?-1:draw[index];
        public string Question=>Finished?"":bank[CurrentId][0];
        public string Option(int n)=>Finished?"":bank[CurrentId][options[index,n]+1];
        public int Correct
        {
            get { if(Finished)return -1; for(int i=0;i<4;i++)if(options[index,i]==0)return i; return -1; }
        }
        public QuizRound(uint seed)
        {
            if(seed==0)seed=1;
            int[] ids=new int[bank.Length];
            for(int i=0;i<ids.Length;i++)ids[i]=i;
            for(int i=0;i<5;i++)
            {
                int j=i+(int)(TableRound.Next(ref seed)%(uint)(ids.Length-i));
                draw[i]=ids[j]; ids[j]=ids[i];
                int shift=(int)(TableRound.Next(ref seed)%4u);
                for(int k=0;k<4;k++)options[i,k]=(k+shift)%4;
            }
        }
        public bool Answer(int pad)
        {
            if(Finished||pad<0||pad>=4)return false;
            bool ok=pad==Correct;
            if(ok)Score++;
            index++;
            return ok;
        }
    }
}
