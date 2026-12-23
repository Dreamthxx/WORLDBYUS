using UnityEngine;

namespace Boxsand
{
    // The shoulder yoke follows the spine. Below it the fabric moves in actor space,
    // so a warp or a hard camera turn cannot leave the robe behind.
    [DefaultExecutionOrder(20)]
    [RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
    public sealed class MantleMotion : MonoBehaviour
    {
        [SerializeField] LocomotionAnimator gait;
        [SerializeField] Transform[] legs;
        [SerializeField, Range(0,1)] float wind = .73f;
        [SerializeField, Range(.1f,1)] float stiffness = .48f;
        public const int Columns = 33, Rows = 18;
        const int Count = Rows*Columns, Fixed = 5*Columns;
        readonly Vector3[] rest = new Vector3[Count], target = new Vector3[Count];
        readonly Vector3[] pos = new Vector3[Count], last = new Vector3[Count], vertices = new Vector3[Count];
        readonly float[] length = new float[Count], width = new float[Count];
        readonly Vector3[] joints = new Vector3[6];
        Mesh cloth;
        Transform actor;
        Vector3 previous, flow;
        Vector3 gust, gustSide;
        float gustTime;
        bool wasDown;
        internal bool Fluttering=>gustTime>0;
        internal void Flutter(Vector3 stroke,Vector3 point)
        {
            gustSide=Vector3.ProjectOnPlane(actor.InverseTransformPoint(point),Vector3.up).normalized;
            // Carry the hem past the legs even for a swing just in front of the robe.
            gust=actor.InverseTransformDirection(stroke.normalized)-gustSide*.68f;
            gust.y=Mathf.Max(gust.y,.64f);
            gustTime=.24f;
        }
        float step = 1f/90;

        void Awake()
        {
            actor = gait.transform;
            cloth = GetComponent<MeshFilter>().mesh;
            cloth.MarkDynamic();
            var source = cloth.vertices;
            for (int i=0;i<Count;i++)
            {
                rest[i]=source[i];
                if (i>=Columns) length[i]=Vector3.Distance(rest[i],rest[i-Columns]);
                if (i%Columns!=0) width[i]=Vector3.Distance(rest[i],rest[i-1]);
                pos[i]=last[i]=actor.InverseTransformPoint(transform.TransformPoint(rest[i]));
            }
            previous=actor.position;
        }

        void OnDestroy() { if (cloth) Destroy(cloth); }

        void LateUpdate()
        {
            float dt=Time.deltaTime;
            if (dt<=0) return;
            Vector3 delta=actor.InverseTransformDirection(actor.position-previous);
            previous=actor.position;
            bool warp=delta.sqrMagnitude>4||wasDown&&gait.Buckle==0;
            wasDown=gait.Buckle>0;
            gustTime=warp?0:Mathf.Max(0,gustTime-dt);
            float push=gustTime*(1-Mathf.Exp(-(.24f-gustTime)*48));
            flow=Vector3.Lerp(flow,warp?Vector3.zero:Vector3.ClampMagnitude(delta/dt,12),1-Mathf.Exp(-dt*13));
            for (int j=0;j<6;j++) joints[j]=actor.InverseTransformPoint(legs[j].position);
            var body=actor.worldToLocalMatrix*transform.localToWorldMatrix;
            float speed=flow.magnitude;
            for (int i=0;i<Count;i++)
            {
                var r=rest[i];
                float t=Mathf.InverseLerp(4,Rows-1,i/Columns);
                // Keep the skirt clear of the spine when leaning, gather it when crouching.
                Vector3 goal=body.MultiplyPoint3x4(r);
                Vector3 skirt=new(r.x,body.m13+r.y,r.z);
                goal=Vector3.Lerp(goal,skirt,Mathf.SmoothStep(0,1,t*1.75f));
                goal.y+=Mathf.Max(0,.14f-goal.y)*.95f;
                goal.z-=gait.Crouch*t*t*.3f;
                goal.x*=1+gait.Crouch*t*.28f+gait.Air*t*t*.22f;
                goal.z-=gait.Air*t*t*(.08f+.05f*Mathf.Sin(Time.time*7+r.x*10));
                float billow=t*t*wind;
                float ripple=Mathf.Sin(Time.time*9-r.x*12+t*7);
                goal+=billow*(new Vector3(.44f*gait.Turn+.013f*ripple, .055f*speed+.014f*speed*ripple,0)-flow*.09f);
                goal.y+=.033f*Mathf.Sin(2*Time.time+r.x*7)*billow;
                if(wasDown){
                    // The hem follows the legs across the floor as the torso rolls.
                    var drape=body.MultiplyPoint3x4(r);
                    drape.y=Mathf.Max(.032f,drape.y);
                    goal=Vector3.Lerp(goal,drape,gait.Topple);
                    goal.y=Mathf.Max(.032f,goal.y);
                }
                if(push>0&&i>=Fixed){
                    float near=Mathf.Clamp(.83f+Vector3.Dot(r,gustSide),.48f,1);
                    goal+=gust*(push*near*t*t*2.15f);
                }
                target[i]=goal;
                if (i<Fixed || warp) pos[i]=last[i]=goal;
            }
            // Bounded Verlet substeps and distance constraints preserve the woven edge lengths.
            int substeps=Mathf.Clamp(Mathf.CeilToInt(dt*90),1,6);
            float h=Mathf.Min(dt/substeps,1f/60);
            for(int n=0;n<substeps;n++) Simulate(h);
            var local=transform.worldToLocalMatrix*actor.localToWorldMatrix;
            for (int i=0;i<Count;i++) vertices[i]=local.MultiplyPoint3x4(pos[i]);
            cloth.vertices=vertices;
            cloth.RecalculateNormals();
            cloth.RecalculateBounds();
        }

        void Simulate(float h)
        {
            float decay=Mathf.Exp(-h*10)*Mathf.Min(h/step,3);
            step=h;
            for(int i=Fixed;i<Count;i++)
            {
                Vector3 p=pos[i];
                Vector3 force=(target[i]-p)*(85+240*stiffness)+Vector3.down*10;
                pos[i]+=Vector3.ClampMagnitude((p-last[i])*decay,.12f)+force*(h*h);
                last[i]=p;
            }
            for(int pass=0;pass<4;pass++)
            {
                for(int i=Fixed;i<Count;i++)
                {
                    Constrain(i,i-Columns,length[i],.88f);
                    if(i%Columns!=0) Constrain(i,i-1,width[i],.67f);
                    if(pass==1 || pass==3)
                    {
                        for(int j=0;j<6;j+=3)
                        {
                            Exclude(ref pos[i],joints[j],joints[j+1],.157f);
                            Exclude(ref pos[i],joints[j+1],joints[j+2],.132f);
                        }
                        pos[i].y=Mathf.Max(.055f,pos[i].y);
                    }
                }
            }
        }

        void Constrain(int i,int j,float span,float weight)
        {
            Vector3 diff=pos[i]-pos[j];
            float d=diff.magnitude;
            if (d<.0001f) return;
            Vector3 adjust=diff*(weight*(1-span/d)*(j<Fixed ? 1 : .5f));
            pos[i]-=adjust;
            if (j>=Fixed) pos[j]+=adjust;
        }

        static void Exclude(ref Vector3 p,Vector3 a,Vector3 b,float radius)
        {
            Vector3 ab=b-a;
            float t=Mathf.Clamp01(Vector3.Dot(p-a,ab)/ab.sqrMagnitude);
            Vector3 normal=p-(a+t*ab);
            if(normal.sqrMagnitude<radius*radius) p=a+t*ab+normal.normalized*radius;
        }
    }
}
