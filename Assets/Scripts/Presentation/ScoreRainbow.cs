using UnityEngine;
using UnityEngine.UI;

namespace NestPop.Presentation
{
    public sealed class ScoreRainbow : BaseMeshEffect
    {
        public float Brightness=1f;
        public override void ModifyMesh(VertexHelper mesh)
        {
            if(!IsActive()||mesh.currentVertCount==0)return;
            UIVertex v=default;
            float min=float.PositiveInfinity,max=float.NegativeInfinity;
            for(int i=0;i<mesh.currentVertCount;i++){mesh.PopulateUIVertex(ref v,i);min=Mathf.Min(min,v.position.x);max=Mathf.Max(max,v.position.x);}
            float phase=Time.unscaledTime*.16f;
            float width=Mathf.Max(1,max-min);
            for(int i=0;i<mesh.currentVertCount;i++)
            {
                mesh.PopulateUIVertex(ref v,i);
                Color color=Color.HSVToRGB(Mathf.Repeat(phase+(v.position.x-min)/width*.72f,1),Brightness<.999f?.17f:.48f,Brightness);
                color.a=v.color.a/255f;v.color=color;mesh.SetUIVertex(v,i);
            }
        }
    }
}
