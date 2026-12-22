using UnityEngine;
namespace G3R.Mascot
{
    public sealed class GeroRigProfile : ScriptableObject
    {
        [System.Serializable] public class Part
        {
            public Vector2 offset;
            public Vector2 scale = Vector2.one;
            public float angle;
            public Vector2 pivot = new Vector2(.5f,.5f);
        }
        public Part[] parts = new Part[10];
        public static readonly string[] Names = {"FootLeft","FootRight","ArmRight","Body","Crest","Belly","Cheeks","EyesOpen","MouthSmile","ArmLeft"};
        public void Initialize()
        {
            if(parts == null || parts.Length != 10) parts = new Part[10];
            for(int i=0;i<10;i++) if(parts[i]==null) {
                parts[i]=new Part();
                switch(i) {
                    case 0: parts[i].pivot=new Vector2(.38f,.79f); break;
                    case 1: parts[i].pivot=new Vector2(.62f,.79f); break;
                    case 2: parts[i].pivot=new Vector2(.75f,.54f); break;
                    case 9: parts[i].pivot=new Vector2(.25f,.54f); break;
                    case 4: parts[i].pivot=new Vector2(.46f,.22f); break;
                }
            }
        }
        public Rect Apply(int i, Rect r)
        {
            var p=parts[i]; var center=r.center+p.offset*(r.width/112f);
            var size=Vector2.Scale(r.size,p.scale);
            return new Rect(center-size*.5f,size);
        }
    }
}
