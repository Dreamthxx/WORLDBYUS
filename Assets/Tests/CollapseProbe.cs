#if UNITY_EDITOR
using Boxsand.Magic;
using Boxsand.Frontier;
using UnityEngine;

public sealed partial class MatterProbe
{
    int fallFrame;
    Vector3 trunkTop,landed;
    Quaternion restingAngle;
    Rigidbody treeBody;
    Vector3 fireTop;
    void TreeShot(string name)=>Shot(name,new Vector3(11,23.3f,1),new Vector3(16,20.9f,12),54);
    Rigidbody FindCrown()
    {
        foreach(var rb in cavern.GetComponentsInChildren<Rigidbody>())
            if(rb.transform.Find("Branches"))return rb;
        return null;
    }
    bool ProbeLooseTerrain()
    {
        var data=cavern.store;var sim=cavern.matter;
        if(fallFrame==1 && (cavern.stream.Pending>0||!walker.Grounded))return false;
        var tip=data.map.Home[1].tip;
        if(fallFrame==1){
            trunkTop=data.Local(tip);
            TreeShot("TreeStanding");
            var spell=new SpellRecipe("Cut");
            spell.Add(Rune.Blast).radius=1.55f;
            var at=new Vector3(14.55f,trunkTop.y-3.75f,12);
            FindFirstObjectByType<SpellWorld>().Cast(spell,at,Vector3.right,at);
        }
        if(fallFrame==2){
            treeBody=FindCrown();
            if(!treeBody)return false;
            Check(!data.Get(tip).Solid && sim.BodyCount>0,"trunk and crown removed from static mesh");
            Check(treeBody.GetComponents<Collider>().Length<=20,"bounded compound colliders");
        }
        if(fallFrame==17){
            TreeShot("TreeFalling");
            float angle=Vector3.Angle(Vector3.up,treeBody.transform.up);
            Check(angle>12 && treeBody.worldCenterOfMass.y<trunkTop.y,"tree rotates and drops "+angle);
        }
        if(fallFrame==180){
            TreeShot("TreeLanded");
            landed=treeBody.position;restingAngle=treeBody.rotation;
            Check(Vector3.Angle(Vector3.up,treeBody.transform.up)>45 && landed.y>9,"tree landed on terrain "+landed);
            Check(treeBody.IsSleeping()||treeBody.linearVelocity.sqrMagnitude<.02f,"tree comes to rest "+treeBody.linearVelocity+" sleep="+treeBody.IsSleeping());
            portal.ToggleWild(testFolder);
            portal.ToggleWild(testFolder);
        }
        if(fallFrame==181){
            treeBody=FindCrown();
            if(!treeBody)return false;
            Check((treeBody.position-landed).magnitude<.1f && Quaternion.Angle(treeBody.rotation,restingAngle)<2 &&
                !data.Get(tip).Solid,"restore fallen crown and rotation");
            int before=sim.Removed;
            sim.Blast(treeBody.worldCenterOfMass,1.1f,Aspect.Arcane);
            Check(sim.Removed>before,"second hit on detached timber");
            // A cross-chunk lintel with one isolated support, no tree-specific metadata.
            var pier=new Vector3Int(15,43,31);
            for(int z=-3;z<=3;z++)data.Put(pier+Vector3Int.forward*z+Vector3Int.up,Voxel.Stone(Medium.Rock));
            data.Put(pier,Voxel.Stone(Medium.Wood));
            sim.Blast(data.Local(pier)-Vector3.up*.35f,.8f,Aspect.Arcane);
            int bodies=sim.BodyCount;
            sim.StepMatter();
            Check(sim.BodyCount>bodies && !data.Get(pier+Vector3Int.up).Solid,"detached stone across chunk boundary");
            fireTop=data.Local(data.map.Home[0].tip);
            var fire=new SpellRecipe("Fire cut");
            var blast=fire.Add(Rune.Blast);blast.radius=2.4f;blast.aspect=Aspect.Fire;
            var at=new Vector3(3.45f,fireTop.y-3.55f,10);
            FindFirstObjectByType<SpellWorld>().Cast(fire,at,Vector3.left,at);
        }
        if(fallFrame==213){
            bool found=false;
            foreach(var rb in cavern.GetComponentsInChildren<Rigidbody>())
                if(rb.transform.Find("Branches") && (rb.worldCenterOfMass-fireTop).sqrMagnitude<36)found=true;
            Check(found && !data.Get(data.map.Home[0].tip).Solid,"fire blast carries crown");
        }
        if(fallFrame==235){
            portal.ToggleWild(testFolder);
            Check(cavern.GetComponentsInChildren<Rigidbody>().Length==0,"loose bodies released on exit");
            var targets=Member<GameObject>(portal,"targets");
            portal.Ground.gameObject.SetActive(false);
            targets.SetActive(true);
            var home=walker.transform.position;
            portal.ToggleWild(testFolder);
            Check(portal.Exploring&&!targets.activeSelf,"enter meadow from target range");
            portal.ToggleWild(testFolder);
            Check(!portal.Exploring&&!portal.Inside&&targets.activeSelf&&walker.transform.position==home,
                "restore target range and player");
            portal.ToggleWild(System.IO.Path.Combine(testFolder,"Atlas"));
            fallFrame++;
            return false;
        }
        if(fallFrame>235)return ProbeValleys();
        fallFrame++;return false;
    }
}
#endif
