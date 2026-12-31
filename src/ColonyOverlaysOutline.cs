using System;
using System.Collections.Generic;

namespace OxygenOptional {
    // A tile exposes an edge only if its neighbour is outside the range.
    // Merge identical runs so a solid region needs at most nine rectangles.
    internal sealed class GasCoverage {
        internal const int Left=1, Right=2, Bottom=4, Top=8, MaskCount=16;
        internal struct Span {
            internal readonly int x,y,right,top;
            internal Span(int x,int y,int right,int top) {
                this.x=x; this.y=y; this.right=right; this.top=top;
            }
        }
        internal readonly List<Span>[] spans=new List<Span>[MaskCount];
        internal bool Empty { get; private set; }
        internal bool[] cells;
        int[] above;
        int width,height,x0,y0;
        internal GasCoverage() {
            for(int i=0;i<spans.Length;i++) spans[i]=new List<Span>();
        }
        internal void SetArea(int x,int y,int w,int h) {
            width=w; height=h; x0=x; y0=y;
            int n=w*h;
            if(cells==null || cells.Length<n) cells=new bool[n+n/4];
            else Array.Clear(cells,0,n);
            if(above==null || above.Length<w*MaskCount) above=new int[(w+w/4)*MaskCount];
        }
        internal void Collect() {
            Empty=true;
            foreach(var list in spans) list.Clear();
            Array.Clear(above,0,width*MaskCount);
            for(int y=0;y<height;y++) {
                int start=0,mask=-1;
                for(int x=0;x<=width;x++) {
                    int i=y*width+x,next=-1;
                    if(x<width && cells[i]) {
                        next=(x==0 || !cells[i-1]?Left:0) | (x==width-1 || !cells[i+1]?Right:0) |
                             (y==0 || !cells[i-width]?Bottom:0) | (y==height-1 || !cells[i+width]?Top:0);
                    }
                    if(next==mask) continue;
                    if(mask>=0) AddRun(mask,start,x,y);
                    start=x;
                    mask=next;
                }
            }
        }
        void AddRun(int mask,int start,int end,int y) {
            Empty=false;
            var list=spans[mask];
            int slot=mask*width+start, index=above[slot]-1;
            if(index>=0) {
                var previous=list[index];
                if(previous.top==y0+y && previous.right==x0+end) {
                    list[index]=new Span(previous.x,previous.y,previous.right,y0+y+1);
                    return;
                }
            }
            list.Add(new Span(x0+start,y0+y,x0+end,y0+y+1));
            above[slot]=list.Count;
        }
    }
}
