using UnityEngine;
using Within.Core;

namespace Within.Presentation
{
    // Temporary IMGUI prototype: tap source, then destination. No art assets required.
    public sealed class Prototype : MonoBehaviour
    {
        private Game game;
        private bool fromTray;
        private int selected = -1;
        private GUIStyle pieceStyle, titleStyle;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<Prototype>() == null)
                new GameObject("WITHIN Prototype").AddComponent<Prototype>();
        }
        private void Awake()
        {
            Screen.orientation = ScreenOrientation.Portrait;
            Application.targetFrameRate = 60;
            Restart();
        }
        private void Restart()
        {
            game = new Game(unchecked((uint)System.Environment.TickCount));
            selected = -1;
        }
        private static string Label(Piece p)
        {
            if (p == null) return "+";
            string symbol = p.Shape == Shape.Circle ? "O" : p.Shape == Shape.Square ? "[]" : "/\\";
            return symbol + "\n" + p.Outer + " > " + p.Inner;
        }
        private void OnGUI()
        {
            if (pieceStyle == null)
            {
                pieceStyle = new GUIStyle(GUI.skin.button) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
                titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleCenter };
            }
            Rect safe = Screen.safeArea;
            float scale = Mathf.Min(safe.width / 360f, safe.height / 640f);
            float x = safe.x + (safe.width - 360 * scale) / 2;
            float y = Screen.height - safe.yMax + (safe.height - 640 * scale) / 2;
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(x,y,0), Quaternion.identity, new Vector3(scale,scale,1));
            GUI.Box(new Rect(0,0,360,640), "");
            GUI.Label(new Rect(0,15,360,45), "WITHIN", titleStyle);
            GUI.Label(new Rect(0,65,360,45), game.Score.ToString(), titleStyle);
            GUI.Label(new Rect(20,115,320,25), "Combo: " + game.Combo);
            bool over = game.IsOver;
            for (int i = 0; i < Game.BoardSize; i++)
            {
                var r = new Rect(24 + i%3*106,155 + i/3*106,100,100);
                GUI.backgroundColor = selected == i && !fromTray ? Color.cyan : Color.white;
                if (GUI.Button(r,Label(game.Board(i)),pieceStyle) && !over)
                {
                    if (selected >= 0 && game.Move(fromTray,selected,i)) selected = -1;
                    else if (game.Board(i) != null) { selected = i; fromTray = false; }
                    else selected = -1;
                }
            }
            GUI.backgroundColor = Color.white;
            GUI.Label(new Rect(24,480,310,25), over ? "No moves left" : "Choose piece, then destination");
            for (int i = 0; i < Game.TraySize; i++)
            {
                GUI.backgroundColor = selected == i && fromTray ? Color.cyan : Color.white;
                if (GUI.Button(new Rect(24+i*106,510,100,75),Label(game.Tray(i)),pieceStyle) && !over && game.Tray(i) != null)
                { selected = i; fromTray = true; }
            }
            GUI.backgroundColor = Color.white;
            if (GUI.Button(new Rect(110,600,140,32),"Restart")) Restart();
            GUI.matrix = previous;
        }
    }
}
