using UnityEditor;
using UnityEngine;
using G3R.Mascot;

public sealed class GeroRigEditor : EditorWindow
{
    const string Path = "Assets/Resources/G3R/Mascot/GeroRigProfile.asset";
    GeroRigProfile profile;
    GeroRig rig;
    Texture2D master;
    int selected, mode;
    bool animate;
    double start;
    Vector2 scroll;
    [MenuItem("G3R/GERO Rig Editor")]
    static void Open() => GetWindow<GeroRigEditor>("GERO Rig");
    void OnEnable() {
        minSize=new Vector2(640,600);
        profile=AssetDatabase.LoadAssetAtPath<GeroRigProfile>(Path);
        if(profile==null) { profile=CreateInstance<GeroRigProfile>(); profile.Initialize(); }
        else profile.Initialize();
        rig=new GeroRig();
        master=Resources.Load<Texture2D>("G3R/Mascot/GeroMaster");
        start=EditorApplication.timeSinceStartup;
    }
    void Update() { if(animate) Repaint(); }
    void OnGUI() {
        if(profile==null || rig==null) return;
        if(!rig.Ready) EditorGUILayout.HelpBox("Missing or incompatible rig textures.",MessageType.Warning);
        EditorGUILayout.BeginHorizontal();
        animate=EditorGUILayout.ToggleLeft("Animate",animate,GUILayout.Width(90));
        int next=EditorGUILayout.Popup(mode,new[]{"Idle","Welcome","Tap","Blink","Sleep","Wake"});
        if(next!=mode){mode=next;start=EditorApplication.timeSinceStartup;}
        if(GUILayout.Button("Replay")) start=EditorApplication.timeSinceStartup;
        if(GUILayout.Button("Save profile")) Save();
        EditorGUILayout.EndHorizontal();
        float size=Mathf.Min((position.width-36)/2,340);
        var area=GUILayoutUtility.GetRect(position.width,size+28);
        var left=new Rect(8,area.y+22,size,size);
        var right=new Rect(size+24,area.y+22,size,size);
        GUI.Label(new Rect(left.x,area.y,size,20),"Original");
        GUI.Label(new Rect(right.x,area.y,size,20),"Layered preview");
        EditorGUI.DrawRect(left,new Color(.34f,.23f,.19f));
        EditorGUI.DrawRect(right,new Color(.34f,.23f,.19f));
        if(master!=null) GUI.DrawTexture(left,master,ScaleMode.ScaleToFit,true);
        float t=animate?(float)(EditorApplication.timeSinceStartup-start):0;
        float age=animate?t:100f;
        float idle=mode==4?30f:0f;
        var local=GeroMotion.Pose(new Rect(0,0,112,112),t,!animate,mode==2?age:100f,mode==1?age:100f,idle,mode==5?age:100f);
        if(rig.Ready) for(int i=0;i<rig.Count;i++){
            rig.PartPose(i,t,mode==1?age:100f,mode==2?age:100f,idle,!animate,out var pivot,out var angle,out var offset);
            var part=profile.Apply(i,local); part.position+=offset*(local.width/112f);
            float k=size/112f;
            var r=new Rect(right.x+part.x*k,right.y+part.y*k,part.width*k,part.height*k);
            var p=profile.parts[i]; var matrix=GUI.matrix;
            GUIUtility.RotateAroundPivot(-angle-p.angle,new Vector2(r.x+r.width*p.pivot.x,r.y+r.height*p.pivot.y));
            GUI.DrawTexture(r,rig.TextureAt(i,mode==4||mode==3),ScaleMode.StretchToFill,true);
            GUI.matrix=matrix;
        }
        selected=GUILayout.Toolbar(selected,new[]{"L foot","R foot","R arm","Body","Crest","Belly","Cheeks","Eyes","Mouth","L arm"});
        scroll=EditorGUILayout.BeginScrollView(scroll);
        var partData=profile.parts[selected];
        EditorGUI.BeginChangeCheck();
        var offsetNew=EditorGUILayout.Vector2Field("Offset (menu units)",partData.offset);
        var scaleNew=EditorGUILayout.Vector2Field("Scale",partData.scale);
        var angleNew=EditorGUILayout.Slider("Angle",partData.angle,-90,90);
        var pivotNew=EditorGUILayout.Vector2Field("Pivot (top-left 0–1)",partData.pivot);
        if(EditorGUI.EndChangeCheck()){
            Undo.RecordObject(profile,"Adjust GERO part");
            partData.offset=offsetNew;
            partData.scale=new Vector2(Mathf.Clamp(scaleNew.x,.1f,3),Mathf.Clamp(scaleNew.y,.1f,3));
            partData.angle=angleNew;
            partData.pivot=new Vector2(Mathf.Clamp01(pivotNew.x),Mathf.Clamp01(pivotNew.y));
            EditorUtility.SetDirty(profile); Repaint();
        }
        if(GUILayout.Button("Reset selected part")){
            Undo.RecordObject(profile,"Reset GERO part");profile.parts[selected]=null;profile.Initialize();EditorUtility.SetDirty(profile);
        }
        EditorGUILayout.EndScrollView();
    }
    void Save(){
        if(!AssetDatabase.Contains(profile)) AssetDatabase.CreateAsset(profile,Path);
        EditorUtility.SetDirty(profile);AssetDatabase.SaveAssets();
    }
}
