using UnityEngine;

namespace Boxsand.Magic
{
    internal enum SoundEvent
    {
        Bolt, Beam, Field, Close, Blast, Warp, Matter, Hit, Pierce, Bounce,
        Freeze, Resume, Capture, Release, Reflect, Erase, Amplify, Infuse, Pull, Count
    }

    // Snapshot the actual cast, including modified or restored bodies. Never walk
    // the recipe looking for a future child. Only executed events enter the mix.
    internal struct SpellAudioProfile
    {
        public SoundEvent kind;
        public Aspect element;
        public Layer surface;
        public float weight, rush, rapid, gain, pan;
        public int count;

        public static float Weight(float radius,bool area) =>
            Mathf.Clamp(Mathf.Log(Mathf.Max(.05f,radius)/(area?2.25f:.21f),2),-1.25f,2.5f);

        public static SpellAudioProfile Resolve(SoundEvent kind,Inscription node,Vector3 delta,Vector3 right,
            SpellBody body,int rapid,Layer surface)
        {
            bool area=node.rune is not (Rune.Beam or Rune.Bolt);
            float size=Weight(body?body.radius:node.Radius,area);
            float speed=body?body.speed:node.Speed;
            return new SpellAudioProfile {
                kind=kind, element=node.aspect, count=1, surface=surface,
                weight=size, rush=node.rune==Rune.Bolt?Mathf.Clamp((speed-23)/23,-.8f,1.6f):0,
                rapid=rapid/60f,
                pan=Mathf.Clamp(Vector3.Dot(delta.normalized,right)*.82f,-.82f,.82f),
                gain=(1+.091f*size)/Mathf.Sqrt(1+delta.sqrMagnitude*.0028f)
            };
        }
    }

    // One aggregate per similar event per simulation frame, including fans,
    // copied bodies and volleys, without spawning an emitter per projectile.
    internal sealed class CastAudio
    {
        readonly SpellAudioProfile[] batch=new SpellAudioProfile[24];
        readonly FlightAudio flights=new();
        readonly SpellLayerMix mixer;
        int count;
        internal Transform Listener;

        internal CastAudio(SpellLayerMix mixer) => this.mixer=mixer;

        internal void Play(SoundEvent kind,Vector3 point,Inscription node,SpellBody body=null,
            int rapid=0,Layer surface=Layer.Dust)
        {
            Vector3 delta=Listener?point-Listener.position:Vector3.zero;
            if(delta.sqrMagnitude>10000)return;
            var next=SpellAudioProfile.Resolve(kind,node,delta,Listener?Listener.right:Vector3.right,body,rapid,surface);
            int quietest=0;
            for(int i=0;i<count;i++)
            {
                ref var p=ref batch[i];
                if(p.gain<batch[quietest].gain)quietest=i;
                if(p.kind!=kind || p.element!=next.element || p.surface!=surface)continue;
                float pan=p.pan+(next.pan-p.pan)/(p.count+1);
                next.count=p.count+1;
                if(next.gain>p.gain)p=next;
                p.count=next.count;
                p.pan=pan;
                return;
            }
            if(count<batch.Length)batch[count++]=next;
            else if(next.gain>batch[quietest].gain)batch[quietest]=next;
        }

        internal void Update(System.Collections.Generic.List<SpellBody> active,Transform actor,bool paused)
        {
            for(int i=0;i<count;i++)mixer.Enqueue(batch[i]);
            count=0;
            flights.Update(active,actor,Listener,paused,mixer);
        }

        internal void Clear()
        {
            count=0;
            flights.Stop(mixer);
        }
    }
}
