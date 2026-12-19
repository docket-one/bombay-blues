using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

namespace BombayBlues.Experiences
{
    // Test LAN only. Hold D-pad left to speak. Headphones required.
    public sealed class RaceVoice : MonoBehaviour
    {
        AudioClip mic;
        int offset;
        bool held;
        readonly float[] block=new float[320];
        readonly Dictionary<int,Speaker> speakers=new Dictionary<int,Speaker>();
        public bool Talking => mic!=null;
        sealed class Speaker
        {
            public AudioSource source;
            readonly Queue<float> queue=new Queue<float>(3200);
            public void Add(byte[] data)
            {
                lock(queue)
                {
                    while(queue.Count>2560)queue.Dequeue();
                    for(int i=2;i<642;i+=2)queue.Enqueue((short)(data[i]|data[i+1]<<8)/32768f);
                }
            }
            public void Fill(float[] data)
            {
                lock(queue)for(int i=0;i<data.Length;i++)data[i]=queue.Count>0?queue.Dequeue():0f;
            }
        }
        public void Receive(int id,byte[] data)
        {
            if (id < 1 || id > 8 || data.Length != 642) return;
            if(!speakers.TryGetValue(id,out var s))
            {
                s=new Speaker();
                s.source=gameObject.AddComponent<AudioSource>();
                s.source.clip=AudioClip.Create("Room voice",16000,1,16000,true,s.Fill);
                s.source.loop=true;
                s.source.volume=.5f;
                s.source.Play();
                speakers[id]=s;
            }
            s.Add(data);
        }
        public void Leave(int id)
        {
            if(!speakers.TryGetValue(id,out var s))return;
            s.source.Stop();
            Destroy(s.source.clip);
            Destroy(s.source);
            speakers.Remove(id);
        }
        internal void Pump(RoomTransport socket)
        {
            bool down=Gamepad.current?.dpad.left.isPressed==true || Keyboard.current?.vKey.isPressed==true;
            if(CardboardXR.Interaction.GazePointer.SystemInputActive || !down || !Application.isFocused){StopMic();return;}
            if(!held)
            {
                held=true;
#if UNITY_ANDROID && !UNITY_EDITOR
                if(!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                {
                    UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
                    return;
                }
#endif
                if(Microphone.devices.Length==0)return;
                mic=Microphone.Start(null,true,1,16000);
                offset=0;
                if(mic!=null && (mic.channels!=1 || mic.frequency!=16000))StopMic();
            }
            if(mic==null)return;
            int pos=Microphone.GetPosition(null);
            if(pos<0){StopMic();return;}
            int pending=(pos-offset+mic.samples)%mic.samples;
            if(pending>1280){offset=pos;return;}
            while(pending>=320)
            {
                if(!mic.GetData(block,offset))break;
                var bytes=new byte[642];bytes[0]=35;
                for(int i=0;i<320;i++)
                {
                    short v=(short)(Mathf.Clamp(block[i],-1,1)*32767);
                    bytes[2+i*2]=(byte)v; bytes[3+i*2]=(byte)(v>>8);
                }
                socket.Send(bytes);offset=(offset+320)%mic.samples;pending-=320;
            }
        }
        public void StopMic()
        {
            held=false;
            if(mic==null)return;
            Microphone.End(null);Destroy(mic);mic=null;
        }
        void OnApplicationPause(bool paused){if(paused)StopMic();}
        void OnApplicationFocus(bool focus){if(!focus)StopMic();}
        void OnDisable(){StopMic();foreach(int id in new List<int>(speakers.Keys))Leave(id);}
    }
}
