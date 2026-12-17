namespace BombayBlues.Experiences
{
    // Escape intensity is deliberately opt-in. The selected settings survive pause, not a place change.
    public sealed class ScenicQuietState
    {
        public const int Off=0, Gentle=1, Natural=2;
        readonly int stops;
        public ScenicQuietState(bool hasRain,int stops)
        {
            HasRain=hasRain;
            this.stops=stops>0?stops:0;
            Rain=hasRain?Gentle:Off;
        }
        public bool HasRain { get; }
        public bool Paused { get; private set; }
        public int Sound { get; private set; }=Gentle;
        public int Rain { get; private set; }
        public int GuideIndex { get; private set; }=-1;
        public float Gain => Paused?0f:Sound==Natural?.82f:Sound==Gentle?.43f:0f;
        public float RainRate => Paused?0f:Rain==Natural?820f:Rain==Gentle?270f:0f;
        public void TogglePause()=>Paused=!Paused;
        public void CycleSound()=>Sound=(Sound+1)%3;
        public bool CycleRain()
        {
            if(!HasRain)return false;
            Rain=(Rain+1)%3;return true;
        }
        public void StepGuide() { GuideIndex=GuideIndex+1<stops?GuideIndex+1:-1; }
        public void CloseGuide()=>GuideIndex=-1;
    }
}
