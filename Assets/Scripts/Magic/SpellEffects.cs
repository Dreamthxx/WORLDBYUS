using UnityEngine;

namespace Boxsand.Magic
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class SpellEffects : MonoBehaviour
    {
        [SerializeField] SpellFlash flashPrefab;
        [SerializeField] Light glow;
        [SerializeField, Range(0,1)] float volume = .25f;
        readonly SpellFlash[] flashes = new SpellFlash[32];
        int cursor;
        internal SpellAudio Audio { get; private set; }
        AudioClip carrier;
        Transform listener;
        float lastBurst=-1;
        ImpactBurst bodyHit,enemyHit;
        internal bool BurstVisible=>bodyHit!=null&&bodyHit.Visible;
        internal void ClearImpacts()
        {
            bodyHit?.Hide();
            enemyHit?.Hide();
        }
        public float Gain { get; set; }=1;

        void Awake()
        {
            listener=Camera.main?Camera.main.transform:null;
            var source=GetComponent<AudioSource>();
            int rate=AudioSettings.outputSampleRate;
            Audio=new SpellAudio(rate);
            Audio.Spells.Listener=listener;
            Audio.Gain=volume*Gain;
            source.playOnAwake=false;
            source.spatialBlend=0;
            source.priority=16;
            source.loop=true;
            carrier=AudioClip.Create("Spell mix",4800,2,48000,false);
            source.clip=carrier;
            source.Play();
            for (int i=0; i<8; i++)
            {
                flashes[i] = Instantiate(flashPrefab,transform);
                flashes[i].gameObject.SetActive(false);
            }
        }

        void OnDestroy()
        {
            bodyHit?.Dispose();
            enemyHit?.Dispose();
            if(carrier)Destroy(carrier);
        }

        void OnAudioFilterRead(float[] data,int channels)=>Audio?.Render(data,channels);

        // Called on contact, never polled per listener or per world cell.
        internal void Actor(SpellAudio.Cue cue,Vector3 at,float level,float range=21)
        {
            if(!listener||Audio==null||level<=0)return;
            Vector3 delta=at-listener.position;
            float distance2=delta.sqrMagnitude;
            if(distance2>=range*range)return;
            float fade=1-distance2/(range*range);
            Audio.Post(cue,level*fade*fade,Vector3.Dot(delta.normalized,listener.right)*.78f);
        }

        void At(SpellAudio.Cue cue,Vector3 at,float level)
        {
            Vector3 delta=listener?at-listener.position:Vector3.zero;
            float pan=listener?Vector3.Dot(delta.normalized,listener.right)*.55f:0;
            Audio.Post(cue,level/Mathf.Sqrt(1+delta.sqrMagnitude*.0012f),pan);
        }

        internal void Rite(Vector3 point,bool heal)
        {
            At(heal?SpellAudio.Cue.Cast:SpellAudio.Cue.Stone,point,heal?.37f:.68f);
        }

        internal SpellFlash PreviewFlash=>flashPrefab;
        SpellFlash lastContact;
        internal void Contact(Vector3 at,Vector3 normal,Aspect style,EffectStyle look){
            lastContact=Next();
            lastContact.Contact(at,normal,style,.82f,look);
            Illuminate(at,style,look,normal);
        }
        internal bool Explosion(Vector3 at,Aspect style,float size,EffectStyle look=default)
        {
            bool combined=lastContact&&lastContact.AtContact(at);
            if(combined)lastContact.Play(at,at,style,size,false,look,lastContact.ContactNormal);
            else Next().Play(at,at,style,size,false,look);
            Illuminate(at,style,look,combined?lastContact.ContactNormal:Vector3.up);
            return combined;
        }

        public void Dash(Vector3 point)
        {
            Audio.Post(SpellAudio.Cue.Dash,.79f);
            Next().Play(point,point,Aspect.Arcane,.7f,false);
        }

        internal void Scorch(){
            Audio.World.Play(Reaction.Ignite,.42f,0);
            Audio.Post(SpellAudio.Cue.Rustle,.52f);
        }
        internal void BodyHit(Vector3 point,Vector3 stroke,float weight)
        {
            bodyHit??=new ImpactBurst(transform,"Body impact");
            bodyHit.Show(point,stroke,weight,new Color(.91f,.62f,.34f));
            // Pair the dry crack with a lower, heavier contact on the existing mixer.
            At(SpellAudio.Cue.Strike,point,.76f+.31f*weight);
            At(SpellAudio.Cue.Stone,point,.62f+.49f*weight);
        }

        internal void Confirm(Vector3 at, Aspect style, bool direct, bool mobile,Vector3 direction,bool sustainedHit=false,EffectStyle look=default,bool flash=true)
        {
            if (Time.unscaledTime-lastBurst >= .026f)
            {
                lastBurst = Time.unscaledTime;
                if(mobile){
                    enemyHit??=new ImpactBurst(transform,"Spell impact");
                    enemyHit.Show(at,direction,direct?.77f:.53f,look.Painted?look.Light(style):SpellVisual.Tint(style));
                    if(flash&&!sustainedHit)Next().Play(at,at,style,.76f,false,look,-direction);
                }else if(flash){
                    Next().Strike(at,style,direct,look);
                    Illuminate(at,style,look);
                }
            }
            At(SpellAudio.Cue.Strike,at,sustainedHit?.12f:direct?1.15f:.72f);
        }

        internal void Shift(Vector3 delta){
            if(glow.enabled)glow.transform.position+=delta;
            foreach(var f in flashes)if(f&&f.gameObject.activeSelf)f.transform.position+=delta;
        }
        internal void EndVolumes(LuaCast owner){
            foreach(var slot in flashes)if(slot&&slot.Owner==owner)slot.gameObject.SetActive(false);
        }
        internal SpellFlash Next()
        {
            int oldest=-1;
            for(int i=0;i<flashes.Length;i++){
                cursor=(cursor+1)%flashes.Length;
                if(!flashes[cursor]||!flashes[cursor].gameObject.activeSelf){oldest=cursor;break;}
                if(oldest<0&&flashes[cursor].Owner==null)oldest=cursor;
            }
            if(oldest>=0)cursor=oldest;
            var v = flashes[cursor];
            if (!v) flashes[cursor] = v = Instantiate(flashPrefab,transform);
            v.gameObject.SetActive(true);
            return v;
        }

        internal void Cast(Vector3 at, SpellRecipe recipe,EffectStyle look=default)
        {
            var aspect = SpellVisual.First(recipe);
            Audio.Post(SpellAudio.Cue.Cast,.23f-recipe.Root.Faster*.0017f);
            Next().Release(at,aspect,look);
            Illuminate(at,aspect,look);
        }

        internal Light Pulse=>glow;
        void Illuminate(Vector3 at, Aspect style,EffectStyle look=default,Vector3 normal=default)
        {
            glow.transform.position = at+normal*.24f;
            glow.color = look.Painted?look.Light(style):SpellVisual.Tint(style);
            glow.intensity = 2.4f;
            glow.enabled = true;
        }

        internal void Pop(Vector3 at, Aspect style, float size,bool impact=true,EffectStyle look=default)
        {
            Next().Play(at,at,style,size,false,look);
            Illuminate(at,style,look);
            if(impact)At(SpellAudio.Cue.Stone,at,style is Aspect.Storm or Aspect.Water or Aspect.Frost?.23f:.53f);
        }

        SpellFlash sustained;
        internal void TrackBeam(Vector3 from,Vector3 to,Aspect style,float width,EffectStyle look,float elapsed)
        {
            if(!sustained){
                sustained=Instantiate(flashPrefab,transform);
                sustained.enabled=false;
            }
            if(!sustained.gameObject.activeSelf)sustained.gameObject.SetActive(true);
            sustained.Sustain(from,to,style,width,look,elapsed);
            Audio.Beam=.12f+.1f*width;
        }
        internal void StopBeam()
        {
            if(sustained)sustained.gameObject.SetActive(false);
            if(Audio!=null)Audio.Beam=0;
        }

        internal void Line(Vector3 from, Vector3 to, Aspect style, float width,EffectStyle look=default) =>
            Next().Play(from,to,style,width,true,look);

        void Update()
        {
            Audio.Gain=volume*Gain;
            bodyHit?.Tick();
            enemyHit?.Tick();
            if (!glow.enabled) return;
            glow.intensity = Mathf.MoveTowards(glow.intensity,0,Time.deltaTime*21);
            if (glow.intensity <= 0) glow.enabled = false;
        }

        public void Clear()
        {
            ClearImpacts();
            StopBeam();
            Audio.Spells.Clear();
            foreach (var v in flashes) if (v) v.gameObject.SetActive(false);
            glow.enabled = false;
            // The previous room tail decays naturally through a reset.
        }
    }
}
