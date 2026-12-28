using UnityEngine;
namespace NestPop.Presentation
{
    internal sealed class GameStateController
    {
        internal bool Paused {get;set;}
        internal bool Inactive=>Paused||!Application.isFocused;
        private bool suspended;
        internal bool Transition(bool inactive)
        {
            if(suspended==inactive)return false;
            suspended=inactive;return true;
        }
    }
}
