using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using NestPop.Core;

namespace NestPop.Presentation
{
    public sealed partial class Prototype
    {
        private sealed class AnimationLayer
        {
            public RectTransform root;
            public readonly List<RawImage> images=new List<RawImage>();
            public readonly List<Image> panels=new List<Image>();
            public readonly List<Text> texts=new List<Text>();
            public readonly List<TextMeshProUGUI> sdf=new List<TextMeshProUGUI>();
            public int imagesUsed,panelsUsed,textsUsed,sdfUsed,order;
        }
        private AnimationLayer scoreLayer,motionLayer,activeLayer;
        private AnimationLayer CreateAnimationLayer(string name,int rawCount,int panelCount,int textCount,int sdfCount)
        {
            var o=new GameObject(name,typeof(RectTransform),typeof(Canvas));
            var tr=(RectTransform)o.transform;tr.SetParent(root,false);tr.anchorMin=tr.anchorMax=tr.pivot=new Vector2(0,1);tr.anchoredPosition=Vector2.zero;tr.sizeDelta=root.sizeDelta;
            var layer=new AnimationLayer{root=tr};
            WarmLayer(layer.images,tr,rawCount);WarmLayer(layer.panels,tr,panelCount);WarmLayer(layer.texts,tr,textCount);WarmLayer(layer.sdf,tr,sdfCount);
            return layer;
        }
        private void WarmLayer<T>(List<T> list,RectTransform parent,int count) where T:Graphic
        {
            for(int i=0;i<count;i++){var o=new GameObject(typeof(T).Name,typeof(RectTransform));o.SetActive(false);o.transform.SetParent(parent,false);var g=o.AddComponent<T>();g.raycastTarget=false;list.Add(g);}
        }
        private void BeginLayer(AnimationLayer layer)
        {
            activeLayer=layer;if(layer.root.GetSiblingIndex()!=drawOrder)layer.root.SetSiblingIndex(drawOrder);drawOrder++;
        }
        private void ResetLayer(AnimationLayer layer){layer.imagesUsed=layer.panelsUsed=layer.textsUsed=layer.sdfUsed=layer.order=0;}
        private void RetireLayer<T>(List<T> list,int used) where T:Graphic
        {for(int i=used;i<list.Count;i++)if(list[i].gameObject.activeSelf)list[i].gameObject.SetActive(false);}
        private void FinishLayer(AnimationLayer layer)
        {RetireLayer(layer.images,layer.imagesUsed);RetireLayer(layer.panels,layer.panelsUsed);RetireLayer(layer.texts,layer.textsUsed);RetireLayer(layer.sdf,layer.sdfUsed);}
        private TGraphic LayerPool<TGraphic>(List<TGraphic> list,ref int cursor) where TGraphic:Graphic
        {
            if(cursor==list.Count)WarmLayer(list,activeLayer.root,1);
            var g=list[cursor++];if(!g.gameObject.activeSelf)g.gameObject.SetActive(true);
            if(g.transform.GetSiblingIndex()!=activeLayer.order)g.transform.SetSiblingIndex(activeLayer.order);activeLayer.order++;return g;
        }
        private TGraphic Pool<TGraphic>(List<TGraphic> list,ref int cursor) where TGraphic:Graphic
        {
            if(activeLayer!=null)
            {
                if(typeof(TGraphic)==typeof(RawImage))return (TGraphic)(Graphic)LayerPool(activeLayer.images,ref activeLayer.imagesUsed);
                if(typeof(TGraphic)==typeof(Image))return (TGraphic)(Graphic)LayerPool(activeLayer.panels,ref activeLayer.panelsUsed);
                if(typeof(TGraphic)==typeof(Text))return (TGraphic)(Graphic)LayerPool(activeLayer.texts,ref activeLayer.textsUsed);
                if(typeof(TGraphic)==typeof(TextMeshProUGUI))return (TGraphic)(Graphic)LayerPool(activeLayer.sdf,ref activeLayer.sdfUsed);
            }
            TGraphic g;
            if(cursor==list.Count)
            {
                var o=new GameObject(typeof(TGraphic).Name,typeof(RectTransform));o.transform.SetParent(root,false);
                g=o.AddComponent<TGraphic>();g.raycastTarget=false;list.Add(g);
            }
            else g=list[cursor];
            cursor++;
            if(!g.gameObject.activeSelf)g.gameObject.SetActive(true);
            if(g.transform.GetSiblingIndex()!=drawOrder)g.transform.SetSiblingIndex(drawOrder);
            drawOrder++;return g;
        }
        private float VisualY(float y)
        {
            // Menus use the extra vertical room without shrinking their controls.
            // Gameplay coordinates, including the tray, remain shared with hit testing.
            return y+extraHeight*(page==Page.Play?.20f:.5f);
        }
        private Rect AnimatedUiRect(Rect r)
        {
            r.y+=cardOffset;
            // Popup geometry stays fixed during opacity transitions.
            return r;
        }
        private float AnimatedUiScale=>1f;
        private float AnimatedUiOpacity=>popupTransform&&drawingSettings?popupOpacity:1f;
        private void Place(RectTransform t,Rect r)
        {
            var anchor=new Vector2(0,1);
            if(t.anchorMin!=anchor)t.anchorMin=anchor;if(t.anchorMax!=anchor)t.anchorMax=anchor;if(t.pivot!=anchor)t.pivot=anchor;
            r=AnimatedUiRect(r);
            var pos=new Vector2(r.x,-VisualY(r.y));var size=new Vector2(r.width,r.height);
            if(t.anchoredPosition!=pos)t.anchoredPosition=pos;if(t.sizeDelta!=size)t.sizeDelta=size;
        }
        private void Fill(Rect r,Color color,IconRegion icon)
        {
            if(icon==null)return;
            Fill(r,color,icon.texture,false,icon.uv);
        }
        private void Fill(Rect r,Color color,Texture texture,bool softMesh=false,Rect? atlasUv=null)
        {
            color.a*=AnimatedUiOpacity;
            var g=Pool(images,ref imageCursor);if(!softMesh&&g.TryGetComponent<GeroSoftMesh>(out var soft)&&soft.enabled)soft.enabled=false;if(g.rectTransform.localRotation!=Quaternion.identity)g.rectTransform.localRotation=Quaternion.identity;Place(g.rectTransform,r);if(g.texture!=texture)g.texture=texture;var uv=atlasUv??new Rect(0,0,1,1);if(g.uvRect!=uv)g.uvRect=uv;if(g.color!=color)g.color=color;
        }
        private void FillParticle(Vector2 center,float size,Color color,Texture texture,float angle)
        {
            var g=Pool(images,ref imageCursor);
            if(g.TryGetComponent<GeroSoftMesh>(out var soft)&&soft.enabled)soft.enabled=false;
            var tr=g.rectTransform;var anchor=new Vector2(0,1);var pivot=new Vector2(.5f,.5f);
            if(tr.anchorMin!=anchor)tr.anchorMin=anchor;if(tr.anchorMax!=anchor)tr.anchorMax=anchor;
            if(tr.pivot!=pivot)tr.pivot=pivot;
            var pos=new Vector2(center.x,-VisualY(center.y));var dimensions=new Vector2(size,size);
            if(tr.anchoredPosition!=pos)tr.anchoredPosition=pos;if(tr.sizeDelta!=dimensions)tr.sizeDelta=dimensions;
            var rotation=Quaternion.Euler(0,0,angle);if(tr.localRotation!=rotation)tr.localRotation=rotation;
            if(g.texture!=texture)g.texture=texture;var uv=new Rect(0,0,1,1);if(g.uvRect!=uv)g.uvRect=uv;if(g.color!=color)g.color=color;
        }
        private void PrepareGameplayFonts()
        {
            if(sdfAttempted)return;sdfAttempted=true;
            sdfBlack=LoadGameplayFont("Black",blackFont);sdfBold=LoadGameplayFont("Bold",boldFont);
            sdfRegular=LoadGameplayFont("Regular",uiFont);sdfMedium=LoadGameplayFont("Medium",mediumFont);
        }
        private TMP_FontAsset LoadGameplayFont(string weight,Font source)
        {
            var asset=Resources.Load<TMP_FontAsset>("NestPopSdf/"+weight);
            if(asset==null)asset=CreateGameplayFont(source);
            if(asset==null)Debug.LogError("NestPop SDF unavailable: "+weight+"; legacy fallback active");
            else if(logUiDiagnostics&&(Application.isEditor||Debug.isDebugBuild))Debug.Log("NestPop SDF ready: "+weight+" / "+asset.atlasPopulationMode+" / "+asset.material.shader.name);
            return asset;
        }
        private TMP_FontAsset CreateGameplayFont(Font sourceFont)
        {
            if(sourceFont==null||Shader.Find("TextMeshPro/Distance Field")==null)return null;
            var asset=TMP_FontAsset.CreateFontAsset(sourceFont,96,9,UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA,2048,2048);
            if(asset==null)return null;
            bool complete=asset.TryAddCharacters(GameplayGlyphs+"%?!…—–’‘“”()[]#&★✓←→↑↓∞№=<>\\\"_@;|−");
            if(complete)asset.atlasPopulationMode=AtlasPopulationMode.Static;
            if(!complete)Debug.LogWarning("NestPop: gameplay SDF atlas has missing glyphs: "+sourceFont.name);
            var atlas=asset.atlasTexture;if(atlas!=null){atlas.filterMode=FilterMode.Bilinear;atlas.wrapMode=TextureWrapMode.Clamp;}
            var material=asset.material;if(material!=null&&material.HasProperty("_Sharpness"))material.SetFloat("_Sharpness",0f);
            if(material!=null&&material.HasProperty("_OutlineSoftness"))material.SetFloat("_OutlineSoftness",.045f);
            return asset;
        }
        private void AnimatedLabel(Rect r,string value,TypeStyle style,float alpha=1)
        {
            if(!SdfLabel(r,value,style,alpha))Label(r,value,style,alpha);
        }
        private sealed class SdfRainbowState
        {
            public bool enabled;
            public float brightness,alpha;
        }
        private readonly Dictionary<TextMeshProUGUI,SdfRainbowState> sdfRainbow=new Dictionary<TextMeshProUGUI,SdfRainbowState>();
        private static void PaintSdfRainbow(TMP_TextInfo info,SdfRainbowState state)
        {
            float left=float.PositiveInfinity,right=float.NegativeInfinity;
            for(int i=0;i<info.characterCount;i++)
            {
                var ch=info.characterInfo[i];if(!ch.isVisible)continue;
                left=Mathf.Min(left,ch.bottomLeft.x);right=Mathf.Max(right,ch.topRight.x);
            }
            if(right<=left)return;
            float hue=Mathf.Repeat(Time.unscaledTime*.35f,1);
            for(int i=0;i<info.characterCount;i++)
            {
                var ch=info.characterInfo[i];if(!ch.isVisible)continue;
                var mesh=info.meshInfo[ch.materialReferenceIndex];
                for(int j=0;j<4;j++)
                {
                    int v=ch.vertexIndex+j;
                    float t=Mathf.Clamp01((mesh.vertices[v].x-left)/(right-left));
                    var c=Color.HSVToRGB(Mathf.Repeat(hue+t*.22f,1),.65f,state.brightness);
                    c.a=state.alpha;mesh.colors32[v]=c;
                }
            }
        }
        private void RefreshSdfRainbowColors()
        {
            foreach(var entry in sdfRainbow)
            {
                var label=entry.Key;var state=entry.Value;
                if(!state.enabled||label==null||!label.isActiveAndEnabled)continue;
                // Force TMP to regenerate even when its text and layout are unchanged.
                // Upload the current hue explicitly to the final mesh.
                label.ForceMeshUpdate(false, false);
                PaintSdfRainbow(label.textInfo,state);
                label.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
            }
        }
        private bool SdfLabel(Rect r,string value,TypeStyle style,float alpha=1,float tilt=0,bool rainbow=false,float brightness=1,float preciseSize=0)
        {
            PrepareGameplayFonts();
            var asset=style.weight==FontWeight.Bold?sdfBold:style.weight==FontWeight.Black?sdfBlack:style.weight==FontWeight.Medium?sdfMedium:sdfRegular;
            if(asset==null)asset=sdfBlack??sdfBold??sdfRegular??sdfMedium;
            if(asset==null)return false;
            var g=Pool(sdfTexts,ref sdfCursor);
            if(g.font!=asset)g.font=asset;
            if(g.text!=value)g.text=value;
            float fontSize=preciseSize>0?preciseSize:style.size;
            const float baseSize=52f;
            if(g.fontSize!=baseSize)g.fontSize=baseSize;
            if(g.enableAutoSizing)g.enableAutoSizing=false;
            r=AnimatedUiRect(r);
            float glyphScale=fontSize/baseSize*AnimatedUiScale;
            if(g.alignment!=TextAlignmentOptions.Center)g.alignment=TextAlignmentOptions.Center;
            if(g.textWrappingMode!=TextWrappingModes.NoWrap)g.textWrappingMode=TextWrappingModes.NoWrap;
            if(g.overflowMode!=TextOverflowModes.Overflow)g.overflowMode=TextOverflowModes.Overflow;
            if(g.richText)g.richText=false;if(g.raycastTarget)g.raycastTarget=false;
            var color=style.color;color.a*=alpha*AnimatedUiOpacity;
            if(g.enableVertexGradient)g.enableVertexGradient=false;
            if(g.color!=(rainbow?Color.white:color))g.color=rainbow?Color.white:color;
            if(!sdfRainbow.TryGetValue(g,out var state))
            {
                state=new SdfRainbowState();sdfRainbow.Add(g,state);
                g.OnPreRenderText+=info=>{if(state.enabled)PaintSdfRainbow(info,state);};
            }
            if(state.enabled!=rainbow){state.enabled=rainbow;g.SetVerticesDirty();}
            if(state.brightness!=brightness||state.alpha!=color.a)
            {state.brightness=brightness;state.alpha=color.a;if(rainbow)g.SetVerticesDirty();}
            // Geometry changes already trigger OnPreRenderText; idle animation updates colors only.
            var tr=g.rectTransform;var anchor=new Vector2(0,1);var pivot=new Vector2(.5f,.5f);
            if(tr.anchorMin!=anchor)tr.anchorMin=anchor;if(tr.anchorMax!=anchor)tr.anchorMax=anchor;if(tr.pivot!=pivot)tr.pivot=pivot;
            var glyphTransformScale=new Vector3(glyphScale,glyphScale,1);
            if(tr.localScale!=glyphTransformScale)tr.localScale=glyphTransformScale;
            var size=new Vector2(r.width/glyphScale,r.height/glyphScale);if(tr.sizeDelta!=size)tr.sizeDelta=size;
            var position=new Vector2(r.center.x,-VisualY(r.center.y));if(tr.anchoredPosition!=position)tr.anchoredPosition=position;
            var rotation=Quaternion.Euler(0,0,tilt);if(tr.localRotation!=rotation)tr.localRotation=rotation;lastSdfTransform=tr;
            return true;
        }
        private void Label(Rect r,string value,TypeStyle style,float alpha=1,bool logo=false,bool rainbow=false,float rainbowDepth=1f)
        {
            if(!logo&&SdfLabel(r,value,style,alpha,rainbow:rainbow,brightness:rainbowDepth))return;
            r=AnimatedUiRect(r);
            float animationScale=AnimatedUiScale;
            var g=Pool(texts,ref textCursor);
            g.TryGetComponent<ScoreRainbow>(out var gradient);
            if(rainbow&&gradient==null)gradient=g.gameObject.AddComponent<ScoreRainbow>();
            if(gradient!=null){if(gradient.enabled!=rainbow)gradient.enabled=rainbow;if(rainbow){gradient.Brightness=rainbowDepth;g.SetVerticesDirty();}}
            var tr=g.rectTransform;if(tr.localRotation!=Quaternion.identity)tr.localRotation=Quaternion.identity;
            var anchor=new Vector2(0,1);if(tr.anchorMin!=anchor)tr.anchorMin=anchor;if(tr.anchorMax!=anchor)tr.anchorMax=anchor;if(tr.pivot!=anchor)tr.pivot=anchor;
            float pixelScale=Mathf.Max(.01f,canvasScale);
            Vector2 origin=root.anchoredPosition;
            var pos=new Vector2((Mathf.Round(origin.x+r.x*pixelScale)-origin.x)/pixelScale,
                (Mathf.Round(origin.y-VisualY(r.y)*pixelScale)-origin.y)/pixelScale);
            if(tr.anchoredPosition!=pos)tr.anchoredPosition=pos;
            var font=ResolveFont(style,value);if(g.font!=font)g.font=font;if(g.text!=value)g.text=value;
            if(font!=null&&font.material!=null&&font.material.mainTexture!=null&&font.material.mainTexture.filterMode!=FilterMode.Bilinear)font.material.mainTexture.filterMode=FilterMode.Bilinear;
            // Rasterize glyphs at actual display resolution, not at the 360px design resolution.
            // Supersample small UI glyphs and keep large glyphs within a practical atlas size.
            bool largeGlyph=style.size>=44;
            float density=Mathf.Max(1,canvasScale)*(logo?3f:largeGlyph?2.5f:1.5f);
            density=Mathf.Min(density,(logo||largeGlyph?512f:384f)/Mathf.Max(1,style.size));
            int physicalSize=Mathf.CeilToInt(style.size*density);
            var textScale=new Vector3(animationScale/density,animationScale/density,1);
            if(g.rectTransform.localScale!=textScale)g.rectTransform.localScale=textScale;
            var textSize=new Vector2(r.width*density/animationScale,r.height*density/animationScale);
            if(g.rectTransform.sizeDelta!=textSize)g.rectTransform.sizeDelta=textSize;
            if(g.fontSize!=physicalSize)g.fontSize=physicalSize;
            var fontStyle=ResolveFontStyle(font,style);if(g.fontStyle!=fontStyle)g.fontStyle=fontStyle;
            if(g.alignment!=TextAnchor.MiddleCenter)g.alignment=TextAnchor.MiddleCenter;
            bool bestFit=!logo&&page!=Page.Play;
            if(g.resizeTextForBestFit!=bestFit)g.resizeTextForBestFit=bestFit;

            int minSize=Mathf.CeilToInt(8*density);
            if(g.resizeTextMinSize!=minSize)g.resizeTextMinSize=minSize;if(g.resizeTextMaxSize!=physicalSize)g.resizeTextMaxSize=physicalSize;
            var color=style.color;color.a*=alpha*AnimatedUiOpacity;if(g.color!=color)g.color=color;
        }
        private readonly TextGenerator iconLabelMeasure=new TextGenerator();
        // Center the icon and the actual text together, not in separate columns.
        private void IconLabel(Rect r,string value,TypeStyle style,IconRegion icon,float size,float gap=6,bool flat=false)
        {
            if(icon==null){Label(r,value,style);return;}
            float density=Mathf.Min(Mathf.Max(1,canvasScale)*1.5f,384f/Mathf.Max(1,style.size));
            var asset=style.weight==FontWeight.Bold?sdfBold:style.weight==FontWeight.Black?sdfBlack:style.weight==FontWeight.Medium?sdfMedium:sdfRegular;
            if(asset!=null)
            {
                float measured=0;foreach(char ch in value)if(asset.characterLookupTable.TryGetValue(ch,out var character))measured+=character.glyph.metrics.horizontalAdvance;
                float sdfWidth=Mathf.Clamp(Mathf.Ceil(measured*style.size/asset.faceInfo.pointSize*asset.faceInfo.scale)+4,1,Mathf.Max(1,r.width-size-gap));
                float left=r.center.x-(size+gap+sdfWidth)*.5f;
                var iconBounds=new Rect(left,r.center.y-size*.5f,size,size);
                if(flat)Fill(iconBounds,style.color,icon);else AccentIcon(iconBounds,icon);
                Label(new Rect(left+size+gap,r.y,sdfWidth,r.height),value,style);return;
            }
            var font=ResolveFont(style,value);
            var settings=new TextGenerationSettings
            {
                font=font,fontSize=Mathf.CeilToInt(style.size*density),
                fontStyle=ResolveFontStyle(font,style),
                scaleFactor=1,lineSpacing=1,richText=false,
                horizontalOverflow=HorizontalWrapMode.Overflow,
                verticalOverflow=VerticalWrapMode.Overflow,
                generationExtents=new Vector2(r.width*density,r.height*density),
                textAnchor=TextAnchor.MiddleCenter,pivot=new Vector2(.5f,.5f),color=Color.white
            };
            float width=Mathf.Clamp(Mathf.Ceil(iconLabelMeasure.GetPreferredWidth(value,settings)/density)+4,1,Mathf.Max(1,r.width-size-gap));
            float x=r.center.x-(size+gap+width)*.5f;
            var iconRect=new Rect(x,r.center.y-size*.5f,size,size);
            if(flat)Fill(iconRect,style.color,icon);else AccentIcon(iconRect,icon);
            Label(new Rect(x+size+gap,r.y,width,r.height),value,style);
        }
        private TypeStyle TextStyle(int size,Color color,bool bold=false)=>TextStyle(size,color,bold?FontWeight.Bold:FontWeight.Regular);
        private TypeStyle TextStyle(int size,Color color,FontWeight weight)=>new TypeStyle{size=size,color=color,weight=weight};
        private Font ResolveFont(TypeStyle style,string value)
        {
            Font font=style.weight==FontWeight.Black?blackFont:style.weight==FontWeight.Bold?boldFont:style.weight==FontWeight.Medium?mediumFont:uiFont;
            // Keep unsupported symbols (such as the achievement checkmark) visible.
            foreach(char glyph in value)
                if(!char.IsControl(glyph)&&!char.IsWhiteSpace(glyph)&&!font.HasCharacter(glyph)&&fallbackFont.HasCharacter(glyph))return fallbackFont;
            return font;
        }
        private FontStyle ResolveFontStyle(Font font,TypeStyle style)=>
            font==fallbackFont&&(style.weight==FontWeight.Bold||style.weight==FontWeight.Black)?FontStyle.Bold:FontStyle.Normal;
        private static Sprite PanelSprite(Texture2D texture)
        {
            float scale=texture.width/128f;
            return Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),200*scale,0,SpriteMeshType.FullRect,new Vector4(30,30,30,30)*scale);
        }
        private void Rounded(Rect r,Color color,float cornerScale=1f,Relief relief=Relief.Flat)
        {
            if(r.width<=0||r.height<=0)return;
            color.a*=AnimatedUiOpacity;
            var g=Pool(panels,ref panelCursor);Place(g.rectTransform,r);
            var sprite=relief==Relief.Raised?raisedSprite:relief==Relief.Recessed?recessedSprite:roundedSprite;
            if(g.sprite!=sprite)g.sprite=sprite;if(g.type!=Image.Type.Sliced)g.type=Image.Type.Sliced;
            if(g.pixelsPerUnitMultiplier!=cornerScale)g.pixelsPerUnitMultiplier=cornerScale;if(g.color!=color)g.color=color;
        }
        private readonly Dictionary<int,Texture2D> smoothButtonFaces=new Dictionary<int,Texture2D>();
        private void PrepareButtonFaces()
        {
            for(int i=1;i<=16;i++)GetSmoothButtonFace(i);
        }
        private Texture2D GetSmoothButtonFace(int bucket)
        {
            if(smoothButtonFaces.TryGetValue(bucket,out var tex))return tex;
            const int h=96;int w=48*bucket;
            tex=new Texture2D(w,h,TextureFormat.RGBA32,false);
            tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
            var pixels=new Color[w*h];
            const float radius=20f;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float dx=Mathf.Max(Mathf.Abs(x+.5f-w*.5f)-(w*.5f-radius),0);
                float dy=Mathf.Max(Mathf.Abs(y+.5f-h*.5f)-(h*.5f-radius),0);
                float a=Mathf.Clamp01((radius+1f-Mathf.Sqrt(dx*dx+dy*dy))*.5f);
                float v=Mathf.Lerp(.82f,1f,Mathf.SmoothStep(0,1,y/(float)(h-1)));
                pixels[y*w+x]=new Color(v,v,v,a);
            }
            tex.SetPixels(pixels);tex.Apply(false,true);smoothButtonFaces[bucket]=tex;return tex;
        }
        private void DrawSmoothButtonFace(Rect r,Color color)
        {
            int bucket=Mathf.Clamp(Mathf.RoundToInt(2*r.width/Mathf.Max(1,r.height)),1,16);
            Fill(r,color,GetSmoothButtonFace(bucket));
        }
        private int pressedVisualButton=-1,pressedVisualRevision=-1;
        private float pressVisualAmount;
        private bool pressVisualHeld;
        private void ReleaseVisualButton(){pressVisualHeld=false;redraw=true;}
        private void TickVisualButton()
        {
            if(pressedVisualButton<0)return;
            if(reducedEffects||pressedVisualRevision!=pageRevision){pressedVisualButton=-1;pressVisualAmount=0;pressVisualHeld=false;redraw=true;return;}
            pressVisualAmount=Mathf.MoveTowards(pressVisualAmount,pressVisualHeld?1f:0f,Time.unscaledDeltaTime/(pressVisualHeld?.08f:.16f));
            redraw=true;
            if(!pressVisualHeld&&pressVisualAmount<=0)pressedVisualButton=-1;
        }
        private bool Action(Rect r,string label,bool primary=false,Color? face=null,int fontSize=17,IconRegion icon=null,bool silent=false,bool invisible=false,IconRegion flatIcon=null)
        {
            if(icon==null&&flatIcon==null&&(label=="Back"||label=="Назад"))flatIcon=BackArrowIcon();
            Rect hitRect=r;
            int visualId=buttonCursor;
            bool held=!reducedEffects&&visualId<uiButtons.Count&&uiButtons[visualId].interactable&&uiButtons[visualId].gameObject.activeSelf&&uiButtons[visualId].GetComponent<EventTrigger>()!=null&&pressedVisualButton==visualId&&pressedVisualRevision==pageRevision;
            if(held)r.y+=2f*Ease(pressVisualAmount);
            Color buttonFace=face??(primary?Accent:ButtonColor);
            // One raised button style across every page, including compact icon buttons.
            if(!invisible)
            {
            float depth=Mathf.Clamp(r.height*.065f,2f,3.5f);
            if(drawingSettings&&!primary)buttonFace=Color.Lerp(buttonFace,Color.white,.04f);
            Color shadow=new Color(.09f,.05f,.15f,.32f*buttonFace.a);
            Rounded(new Rect(r.x,r.y+depth,r.width,r.height-depth),shadow,.65f);
            Color side=Color.Lerp(buttonFace,Color.black,.23f);side.a=buttonFace.a;
            Rounded(new Rect(r.x,r.y+depth*.55f,r.width,r.height-depth),side,.65f);
            DrawSmoothButtonFace(new Rect(r.x,r.y,r.width,r.height-depth),buttonFace);
            if(icon!=null)
            {
                bool compactSettingIcon=icon==soundOnIcon||icon==soundOffIcon||icon==vibrationOnIcon||icon==vibrationOffIcon||icon==musicOnIcon||icon==musicOffIcon;
                Fill(Around(r.center,Mathf.Min(r.width,r.height)*(compactSettingIcon?.50f:.68f)),primary?new Color32(22,58,56,255):Ink,icon);
            }
            else if(flatIcon!=null)IconLabel(new Rect(r.x+6,r.y+2,r.width-12,r.height-4),label,TextStyle(fontSize,primary?new Color32(22,58,56,255):Ink,true),flatIcon,fontSize*.92f,6,true);
            else Label(new Rect(r.x+6,r.y+2,r.width-12,r.height-4),label,TextStyle(fontSize,primary?new Color32(22,58,56,255):Ink,true));
            }
            int id=buttonCursor++;
            Button button;
            if(id==uiButtons.Count)
            {
                var obj=new GameObject("Button hit target",typeof(RectTransform),typeof(Image),typeof(Button));
                obj.transform.SetParent(root,false);
                var hit=obj.GetComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
                button=obj.GetComponent<Button>();button.targetGraphic=hit;button.transition=Selectable.Transition.None;
                button.navigation=new Navigation{mode=Navigation.Mode.None};
                int captured=id;
                button.onClick.AddListener(()=>{if((page==Page.End&&endInputLocked)||(settingsOpen&&captured<settingsFirstButton))return;clickedButton=captured;clickedPage=page;clickedRevision=pageRevision;});
                var trigger=obj.AddComponent<EventTrigger>();
                var down=new EventTrigger.Entry{eventID=EventTriggerType.PointerDown};
                down.callback.AddListener(_=>{if(button.interactable){pressedVisualButton=captured;pressedVisualRevision=pageRevision;pressVisualAmount=0;pressVisualHeld=true;redraw=true;}});
                trigger.triggers.Add(down);
                var up=new EventTrigger.Entry{eventID=EventTriggerType.PointerUp};
                up.callback.AddListener(_=>ReleaseVisualButton());
                trigger.triggers.Add(up);
                uiButtons.Add(button);
            }
            else button=uiButtons[id];
            if(!button.gameObject.activeSelf)button.gameObject.SetActive(true);
            bool interactable=(!drawingSettings||settingsOpen)&&(!settingsOpen||drawingSettings)&&(page!=Page.End||!endInputLocked);
            if(button.interactable!=interactable)button.interactable=interactable;
            Place((RectTransform)button.transform,hitRect);
            if(button.transform.GetSiblingIndex()!=drawOrder)button.transform.SetSiblingIndex(drawOrder);
            drawOrder++;
            if(button.interactable&&clickedButton==id&&clickedPage==page&&clickedRevision==pageRevision){clickedButton=-1;if(!silent)Play(buttonClip);return true;}
            return false;
        }
        private IconRegion backArrowIcon;
        private IconRegion BackArrowIcon()
        {
            if(backArrowIcon!=null)return backArrowIcon;
            // Original HardArtcore SimpleIcons filled back arrow.
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
            texture.LoadImage(System.Convert.FromBase64String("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"),true);
            texture.filterMode=FilterMode.Bilinear;
            texture.wrapMode=TextureWrapMode.Clamp;
            backArrowIcon=new IconRegion{texture=texture,uv=new Rect(0,0,1,1)};
            return backArrowIcon;
        }
        private bool BackButton()
        {
            return Action(new Rect(45,592,270,48),T("Back","Назад"),false,ButtonColor,17);
        }
        private int previousPanels,previousSdfTexts,previousTexts,previousButtons;
        private float nextFontDiagnostic;
        private void FinishFrame()
        {
            if(logUiDiagnostics&&(Application.isEditor||Debug.isDebugBuild)&&Time.unscaledTime>=nextFontDiagnostic)
            {
                nextFontDiagnostic=Time.unscaledTime+10;
                int legacy=textCursor+scoreLayer.textsUsed+motionLayer.textsUsed;
                int sdf=sdfCursor+scoreLayer.sdfUsed+motionLayer.sdfUsed;
                Debug.Log("NestPop text usage: legacy="+legacy+" SDF="+sdf);
            }
            FinishLayer(scoreLayer);FinishLayer(motionLayer);
            // Only retire objects that were used by the preceding full draw.
            for(int i=imageCursor;i<images.Count;i++)if(images[i].gameObject.activeSelf)images[i].gameObject.SetActive(false);
            for(int i=panelCursor;i<previousPanels;i++)if(panels[i].gameObject.activeSelf)panels[i].gameObject.SetActive(false);
            for(int i=sdfCursor;i<previousSdfTexts;i++)if(sdfTexts[i].gameObject.activeSelf)sdfTexts[i].gameObject.SetActive(false);
            for(int i=textCursor;i<previousTexts;i++)if(texts[i].gameObject.activeSelf)texts[i].gameObject.SetActive(false);
            for(int i=buttonCursor;i<previousButtons;i++)if(uiButtons[i].gameObject.activeSelf)uiButtons[i].gameObject.SetActive(false);
            previousPanels=panelCursor;previousSdfTexts=sdfCursor;previousTexts=textCursor;previousButtons=buttonCursor;
            clickedButton=-1;
        }
    }
}
