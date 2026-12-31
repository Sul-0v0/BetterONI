using System;
using System.Collections.Generic;

namespace OxygenOptional {
    // Merge consecutive runs with identical endpoints. Each rectangle is
    // half-open on the right and top, so transparent hatches never overlap.
    internal sealed class GasCoverage {
        internal struct Span {
            internal readonly int x,y,right,top;
            internal Span(int x,int y,int right,int top) {
                this.x=x; this.y=y; this.right=right; this.top=top;
            }
        }
        internal readonly List<Span> spans=new List<Span>();
        internal bool[] cells;
        int[] above;
        int width,height,x0,y0;
        internal void SetArea(int x,int y,int w,int h) {
            width=w; height=h; x0=x; y0=y;
            int n=w*h;
            if(cells==null || cells.Length<n) cells=new bool[n+n/4];
            else Array.Clear(cells,0,n);
            if(above==null || above.Length<w) above=new int[w+w/4];
        }
        internal void Collect() {
            spans.Clear();
            Array.Clear(above,0,width);
            for(int y=0;y<height;y++) {
                int row=y*width,x=0;
                while(x<width) {
                    if(!cells[row+x]) { x++; continue; }
                    int start=x++;
                    while(x<width && cells[row+x]) x++;
                    // One-based indices. The top check rejects stale entries
                    // after a gap without having to clear the table every row.
                    int index=above[start]-1;
                    if(index>=0) {
                        var previous=spans[index];
                        if(previous.top==y0+y && previous.right==x0+x) {
                            spans[index]=new Span(previous.x,previous.y,previous.right,y0+y+1);
                            continue;
                        }
                    }
                    spans.Add(new Span(x0+start,y0+y,x0+x,y0+y+1));
                    above[start]=spans.Count;
                }
            }
        }
    }
}
