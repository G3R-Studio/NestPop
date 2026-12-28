using UnityEngine;
namespace NestPop.Presentation
{
    internal sealed class SaveManager
    {
        internal float Due {get;private set;}=-1;
        internal void Flush(){PlayerPrefs.Save();Due=-1;}
        internal void Queue(){if(Due<0)Due=Time.unscaledTime+1f;}
    }
}
