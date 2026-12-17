using UnityEngine;
using UnityEngine.Video;
namespace BombayBlues.Experiences
{
    // Attach to the CinemaDemo object. Joining must be explicit and local to this session.
    public sealed class MirrorSession : MonoBehaviour
    {
        RoomTransport transport;
        VideoPlayer player;
        bool joined,host;
        float next;
        public string Status {get;private set;}="Solo";
        public bool Join(VideoPlayer source, string room)
        {
            Leave();
            player=source;
            const string url = RoomTransport.Local;
            if(player==null || !player.isPrepared || string.IsNullOrEmpty(url)
                || !(url.StartsWith("wss://") || url.StartsWith("ws://127.0.0.1:"))
                || string.IsNullOrEmpty(room) || !System.Text.RegularExpressions.Regex.IsMatch(room,@"^[a-zA-Z0-9_-]{6,64}$"))return false;
            next=0;
            Status="Joining";
            transport=new RoomTransport();
            _=transport.Run(url.TrimEnd('/')+"/watch_"+room);
            return true;
        }
        public void Leave()
        {
            transport?.Dispose();transport=null;
            player=null;
            Status="Solo";host=joined=false;
        }
        void OnDisable()=>Leave();
        void OnApplicationPause(bool pause){if(pause)Leave();}
        void Update()
        {
            if(transport==null)return;
            if(transport.Ended || player==null || !player.isPrepared){Leave();return;}
            while(transport.Read(out var data))
            {
                if(data[0]==32)
                {
                    joined=true;
                    host=data[1]==1;
                    Status=host?"Hosting":"Following";
                }
                else if(data[0]==34 && data[1]==1){Leave();return;}
                else if(!host && joined && data[0]==36 && data.Length==11 && data[1]==1)
                {
                    var t=System.BitConverter.ToDouble(data,3);
                    if(t<0 || t>player.length || double.IsNaN(t) || double.IsInfinity(t) || data[2]>1)continue;
                    bool play=data[2]==1;
                    if(player.canSetTime && System.Math.Abs(player.time-t)>(play ? .35 : .08))player.time=t;
                    if(play && !player.isPlaying)player.Play();
                    if(!play && player.isPlaying)player.Pause();
                }
            }
            if(!host || Time.unscaledTime<next || player.time<0)return;
            next=Time.unscaledTime+.25f;
            var msg=new byte[11];msg[0]=36;msg[2]=(byte)(player.isPlaying?1:0);
            System.Buffer.BlockCopy(System.BitConverter.GetBytes(player.time),0,msg,3,8);
            transport.Send(msg);
        }
    }
}
