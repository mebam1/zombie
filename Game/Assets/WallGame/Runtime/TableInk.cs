using UnityEngine;
using UnityEngine.UI;

namespace WallGame
{
    // Pixel shapes share a single Graphic per card or playfield and never intercept input.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TableInk : MaskableGraphic
    {
        enum Drawing { Lanes, Meter, CardBack, DashFrame, Lock, WallMark }
        Drawing drawing;
        int current, projected, capacity;
        bool light;
        VertexHelper mesh;
        Rect area;

        public void Lanes(int wall, int next) { drawing = Drawing.Lanes; current = wall; projected = next; SetVerticesDirty(); }
        public void Meter(int value, int next, int max, bool lightCard)
        {
            drawing = Drawing.Meter; current = value; projected = next; capacity = max; light = lightCard; SetVerticesDirty();
        }
        public void Back() { drawing = Drawing.CardBack; SetVerticesDirty(); }
        public void Frame() { drawing = Drawing.DashFrame; SetVerticesDirty(); }
        public void Padlock() { drawing = Drawing.Lock; SetVerticesDirty(); }
        public void Mark() { drawing = Drawing.WallMark; SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); mesh = vh; area = rectTransform.rect;
            if (area.width <= 0 || area.height <= 0) return;
            switch (drawing)
            {
                case Drawing.Lanes: DrawField(); break;
                case Drawing.Meter: DrawMeter(); break;
                case Drawing.CardBack: DrawBack(); break;
                case Drawing.DashFrame: DrawBorder(); break;
                case Drawing.Lock:
                    RectInk(0, 4, 8, 6, color); RectInk(1, 1, 2, 4, color);
                    RectInk(5, 1, 2, 4, color); RectInk(2, 0, 4, 2, color); break;
                case Drawing.WallMark:
                    for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 3; col++)
                        RectInk(3 + col * 9 + (row % 2) * 2, 4 + row * 7, 7, 5, color);
                    break;
            }
            mesh = null;
        }

        Color32 Ink(byte r, byte g, byte b, byte a = 255) { return new Color32(r,g,b,a); }
        void Vertex(Vector2 p, Color32 colour)
        {
            mesh.AddVert(new Vector3(area.xMin + p.x, area.yMax - p.y), colour, Vector2.zero);
        }
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 colour)
        {
            int n = mesh.currentVertCount;
            Vertex(a,colour); Vertex(b,colour); Vertex(c,colour); Vertex(d,colour);
            mesh.AddTriangle(n,n+1,n+2); mesh.AddTriangle(n,n+2,n+3);
        }
        void RectInk(float x, float y, float w, float h, Color32 colour)
        {
            if (w <= 0 || h <= 0) return;
            Quad(new Vector2(x,y), new Vector2(x+w,y), new Vector2(x+w,y+h), new Vector2(x,y+h), colour);
        }
        void Line(float x, float y, float x2, float y2, float thickness, Color32 colour)
        {
            Vector2 a = new Vector2(x,y), b = new Vector2(x2,y2);
            Vector2 n = new Vector2(y - y2, x2 - x).normalized * (thickness * .5f);
            Quad(a+n,b+n,b-n,a-n,colour);
        }
        static float Curve(float x, float width, float top, float rise)
        {
            float t = x / width * 2 - 1;
            return top + rise*t*t;
        }
        void DrawField()
        {
            float w = area.width;
            for (int lane = 0; lane < 3; lane++)
            {
                float top = 67 + lane * 69;
                for (int x = 0; x < w - 7; x += 13)
                    Line(x, Curve(x,w,top,89), x+6, Curve(x+6,w,top,89), 2, Ink(135,186,152,130));
            }
            float stride = (w-38)/32f;
            for (int i = 0; i < 32; i++)
            {
                float left = 19 + i*stride, right = left + stride - 1.6f;
                float ya = Curve(left,w,261,61), yb = Curve(right,w,261,61);
                bool filled = i < current, after = i < projected;
                Color32 face = filled ? after ? Ink(189,113,75) : Ink(255,196,93) :
                    after ? Ink(86,169,153) : Ink(39,70,57);
                Color32 shine = filled ? after ? Ink(226,165,109) : Ink(255,225,145) :
                    after ? Ink(138,211,190) : Ink(67,92,72);
                Quad(new Vector2(left,ya+5),new Vector2(right,yb+5),new Vector2(right,yb+20),new Vector2(left,ya+20),Ink(31,43,33));
                Quad(new Vector2(left,ya),new Vector2(right,yb),new Vector2(right,yb+15),new Vector2(left,ya+15),face);
                Line(left,ya+1,right,yb+1,3,shine);
                Line(left,ya+14,right,yb+14,3,filled?Ink(121,72,50):Ink(35,55,46));
            }
        }
        void DrawMeter()
        {
            if (capacity <= 0) return;
            float step = area.width/capacity, gap = Mathf.Min(2,step*.16f), h=area.height;
            var edge = light ? Ink(119,122,89) : Ink(163,169,142);
            var fill = light ? Ink(66,83,60) : Ink(221,226,193);
            var missing = light ? Ink(238,226,196) : Ink(80,66,68);
            for (int i=0;i<capacity;i++)
            {
                float l=i*step, w=step-gap;
                bool was=i<current, next=i<projected;
                RectInk(l,0,w,h,was && !next ? Ink(137,73,51) : !was && next ? Ink(55,132,109) : edge);
                RectInk(l+1,1,w-2,h-2,was ? next ? fill : Ink(144,68,46) : next ? Ink(95,167,135) : missing);
                if (was && !next)
                {
                    for (int y=1;y<h-1;y++)
                    for (float x=l+1-h+y; x<l+w-1; x+=5)
                    {
                        float start=Mathf.Max(l+1,x),end=Mathf.Min(l+w-1,x+2);
                        RectInk(start,y,end-start,1,Ink(255,223,166));
                    }
                }
                if (!was && next && w>5 && h>4) RectInk(l+2,2,w-4,h-4,Ink(235,238,183));
            }
        }
        void DrawBack()
        {
            float w=area.width,h=area.height;
            var ink=Ink(190,129,85,145);
            for (int x=-(int)h; x<w; x+=14)
            {
                float start=Mathf.Max(0,-x),end=Mathf.Min(h,w-x);
                if(end<=start)continue;
                Line(x+start,start,x+end,end,1,ink);
                Line(x+start,h-start,x+end,h-end,1,ink);
            }
            var rim=Ink(218,174,111);
            for(int inset=3;inset<=6;inset+=3)
            {
                Line(inset,inset,w-inset,inset,1,rim); Line(w-inset,inset,w-inset,h-inset,1,rim);
                Line(inset,h-inset,w-inset,h-inset,1,rim); Line(inset,inset,inset,h-inset,1,rim);
            }
            float cx=w/2,cy=h*.40f,r=Mathf.Min(w*.20f,h*.22f);
            Quad(new Vector2(cx,cy-r),new Vector2(cx+r,cy),new Vector2(cx,cy+r),new Vector2(cx-r,cy),Ink(239,199,129));
            r-=4; var red=Ink(108,64,45);
            Line(cx,cy-r,cx+r,cy,1.5f,red);Line(cx+r,cy,cx,cy+r,1.5f,red);
            Line(cx,cy+r,cx-r,cy,1.5f,red);Line(cx-r,cy,cx,cy-r,1.5f,red);
        }
        void DrawBorder()
        {
            float w=area.width,h=area.height;
            for(float x=0;x<w;x+=10)
            {
                float length=Mathf.Min(6,w-x);
                RectInk(x,0,length,2,color); RectInk(x,h-2,length,2,color);
            }
            for(float y=0;y<h;y+=10)
            {
                float length=Mathf.Min(6,h-y);
                RectInk(0,y,2,length,color); RectInk(w-2,y,2,length,color);
            }
        }
    }
}
