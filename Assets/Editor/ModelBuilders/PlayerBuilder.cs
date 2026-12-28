using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Boxsand.EditorTools
{
    // Reassemble the visual branch in place. The player controller, serialized
    // motion components and scene references belong to the original Wisp shell.
    internal static class PlayerBuilder
    {
        internal const string Path="Assets/Prefabs/Character/Wisp.prefab";
        internal static void Bake()
        {
            var shell=PrefabUtility.LoadPrefabContents(Path);
            try{
                var nodes=new Dictionary<string,Transform>{{"Wisp",shell.transform}};
                bool changed=false;
                T Ensure<T>(Transform t) where T:Component
                {
                    if(t.TryGetComponent<T>(out var component))return component;
                    changed=true;
                    return t.gameObject.AddComponent<T>();
                }
                void Part(string name,string parent,Vector3 position,string mesh=null,string colors=null,
                    Quaternion? rotation=null,Vector3? scale=null,bool active=true)
                {
                    var t=nodes[parent].Find(name);
                    if(!t){
                        t=new GameObject(name){layer=shell.layer}.transform;
                        t.SetParent(nodes[parent],false);
                        changed=true;
                    }
                    nodes.Add(name,t);
                    var q=rotation??Quaternion.identity;
                    var size=scale??Vector3.one;
                    if(t.localPosition!=position||t.localRotation!=q||t.localScale!=size||t.gameObject.activeSelf!=active){
                        t.SetLocalPositionAndRotation(position,q);
                        t.localScale=size;
                        t.gameObject.SetActive(active);
                        changed=true;
                    }
                    if(mesh==null)return;
                    var filter=Ensure<MeshFilter>(t);
                    var view=Ensure<MeshRenderer>(t);
                    var asset=Load<Mesh>("Wayfarer/"+mesh+".asset");
                    if(filter.sharedMesh!=asset){filter.sharedMesh=asset;changed=true;}
                    var materials=Array.ConvertAll(colors.Split(','),key=>{
                        string folder=key switch {
                            "Soul"=>"Nocturne","Storm" or "Graphite" or "Chalk"=>"Studio",_=>"Wayfarer"
                        };
                        return Load<Material>(folder+"/"+key+".mat");
                    });
                    if(!System.Linq.Enumerable.SequenceEqual(view.sharedMaterials,materials)){
                        view.sharedMaterials=materials;changed=true;
                    }
                }

                Part("Model","Wisp",new(0,0,0));
                Part("Hips","Model",new(0,0.943f,0),"Harness","Deep folds,Deep folds,Deep folds");
                Part("Spine","Hips",new(0,0.015f,0),"Surcoat","Ash linen,Ash linen,Ash linen,Ash linen,Ash linen");
                Part("Hood","Spine",new(0,0.563f,0),"Pilgrim head","Ash linen,Deep folds,Clay",scale:new Vector3(1.07f,1.01f,1.04f));
                Part("Sigil","Hood",new(0,0,0),"Sigil","Soul",active:false);
                Part("Mantle","Spine",new(0,0,0),"Plain robe","Ash linen");
                Part("Seal","Mantle",new(0,0.242f,-0.224f),"Seal","Soul",scale:new Vector3(0.97f,1.23f,1),active:false);
                Part("Compass","Spine",new(0,0,-0.066f),"Compass","Soul",active:false);
                Part("Shoulder L","Spine",new(-0.224f,0.407f,0),"Sleeve","Ash linen,Ash linen,Ash linen",rotation:new Quaternion(0.07795476f,0.008881823f,-0.11285425f,0.99050903f));
                Part("Elbow L","Shoulder L",new(0,-0.299f,0),"Vambrace","Deep folds,Deep folds,Deep folds",rotation:new Quaternion(-0.15643448f,0,0,0.98768836f));
                Part("Wrist L","Elbow L",new(0,-0.271f,0),"Glove L","Deep folds");
                Part("Band L","Elbow L",new(0,0,0),"Conduit","Soul",active:false);
                Part("Shoulder R","Spine",new(0.224f,0.407f,0),"Sleeve","Ash linen,Ash linen,Ash linen",rotation:new Quaternion(0.07795476f,-0.008881823f,0.11285425f,0.99050903f));
                Part("Elbow R","Shoulder R",new(0,-0.299f,0),"Vambrace","Deep folds,Deep folds,Deep folds",rotation:new Quaternion(-0.15643448f,0,0,0.98768836f));
                Part("Wrist R","Elbow R",new(0,-0.271f,0),"Glove R","Deep folds");
                Part("Band R","Elbow R",new(0,0,0),"Conduit","Soul",active:false);
                Part("Scarf knot","Spine",new(-0.124f,0.476f,-0.125f),active:false);
                Part("Scarf 0","Scarf knot",new(0,0,0),"Scarf","Storm",rotation:new Quaternion(0.18023382f,0.026936123f,-0.14533432f,0.9724547f));
                Part("Scarf 1","Scarf 0",new(0,-0.168f,0),"Scarf","Storm");
                Part("Scarf 2","Scarf 1",new(0,-0.168f,0),"Scarf","Storm");
                Part("Scarf 3","Scarf 2",new(0,-0.168f,0),"Fringe","Storm,Chalk");
                Part("Thigh L","Hips",new(-0.101f,0,0),"Trouser","Deep folds,Deep folds");
                Part("Knee L","Thigh L",new(0,-0.439f,0),"Greave","Deep folds,Deep folds,Deep folds,Deep folds");
                Part("Ankle L","Knee L",new(0,-0.44f,0),"Boot","Deep folds,Deep folds");
                Part("Coattail L","Hips",new(-0.082f,0.05f,-0.12f),"Tail L","Graphite,Chalk,Storm",rotation:new Quaternion(0.13874409f,0.010919398f,-0.07769555f,0.9872154f),active:false);
                Part("Thigh R","Hips",new(0.101f,0,0),"Trouser","Deep folds,Deep folds");
                Part("Knee R","Thigh R",new(0,-0.439f,0),"Greave","Deep folds,Deep folds,Deep folds,Deep folds");
                Part("Ankle R","Knee R",new(0,-0.44f,0),"Boot","Deep folds,Deep folds");
                Part("Coattail R","Hips",new(0.082f,0.05f,-0.12f),"Tail R","Graphite,Chalk,Storm",rotation:new Quaternion(0.13874409f,-0.010919398f,0.07769555f,0.9872154f),active:false);
                // Link generated parts by name, keeping the existing script IDs and tuning.
                void Bind(Component component,params (string property,UnityEngine.Object target)[] fields)
                {
                    var data=new SerializedObject(component);
                    foreach(var (property,target) in fields){
                        var field=data.FindProperty(property);
                        if(field.objectReferenceValue!=target)field.objectReferenceValue=target;
                    }
                    changed|=data.ApplyModifiedPropertiesWithoutUndo();
                }
                StrideLeg Leg(string side,int sign)
                {
                    var leg=Ensure<StrideLeg>(nodes["Thigh "+side]);
                    Bind(leg,("knee",nodes["Knee "+side]),("ankle",nodes["Ankle "+side]));
                    var data=new SerializedObject(leg);
                    var field=data.FindProperty("side");
                    if(field.intValue!=sign)field.intValue=sign;
                    changed|=data.ApplyModifiedPropertiesWithoutUndo();
                    return leg;
                }
                var motor=shell.GetComponent<HumanMotor>();
                var gait=Ensure<LocomotionAnimator>(nodes["Model"]);
                Ensure<ToonEntity>(nodes["Model"]);
                Bind(gait,("motor",motor),("pelvis",nodes["Hips"]),("left",Leg("L",-1)),("right",Leg("R",1)));
                Bind(Ensure<CastingPose>(nodes["Spine"]),("gait",gait),("motor",motor),
                    ("caster",shell.GetComponentInChildren<Magic.SpellCaster>(true)),("hood",nodes["Hood"]),
                    ("leftArm",nodes["Shoulder L"]),("leftElbow",nodes["Elbow L"]),
                    ("rightArm",nodes["Shoulder R"]),("rightElbow",nodes["Elbow R"]),("wrist",nodes["Wrist R"]));
                var mantle=Ensure<MantleMotion>(nodes["Mantle"]);
                Bind(mantle,("gait",gait));
                var robe=new SerializedObject(mantle);
                var legs=robe.FindProperty("legs");
                string[] order={"Thigh L","Knee L","Ankle L","Thigh R","Knee R","Ankle R"};
                if(legs.arraySize!=order.Length)legs.arraySize=order.Length;
                for(int i=0;i<order.Length;i++){
                    var field=legs.GetArrayElementAtIndex(i);
                    if(field.objectReferenceValue!=nodes[order[i]])field.objectReferenceValue=nodes[order[i]];
                }
                changed|=robe.ApplyModifiedPropertiesWithoutUndo();
                var cloth=nodes["Mantle"].GetComponent<MeshFilter>().sharedMesh;
                if(cloth.vertexCount!=MantleMotion.Columns*MantleMotion.Rows||!cloth.isReadable)
                    throw new InvalidOperationException("Wisp mantle grid mismatch");
                // Only the visual hierarchy is shared by skills and the studio. No input, motor or collider.
                var visual=UnityEngine.Object.Instantiate(nodes["Model"].gameObject);
                try{
                    visual.name="Human";
                    visual.GetComponent<LocomotionAnimator>().enabled=false;
                    visual.GetComponentInChildren<CastingPose>().enabled=false;
                    visual.GetComponentInChildren<MantleMotion>().enabled=false;
                    if(!PrefabUtility.SaveAsPrefabAsset(visual,"Assets/Resources/"+HumanView.Resource+".prefab"))
                        throw new InvalidOperationException("Failed to bake human visual");
                }finally{UnityEngine.Object.DestroyImmediate(visual);}
                if(changed&&!PrefabUtility.SaveAsPrefabAsset(shell,Path))
                    throw new InvalidOperationException("Failed to bake Wisp");
            }finally{PrefabUtility.UnloadPrefabContents(shell);}
        }
        static T Load<T>(string path) where T:UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>("Assets/Art/"+path)??throw new InvalidOperationException(path);
    }
}
