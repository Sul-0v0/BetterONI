using System;
using System.Collections.Generic;

namespace OxygenOptional {
    // One quad per uninterrupted run. World coordinates keep the diagonal
    // pattern continuous across rows, mesh batches and the edge of the view.
    internal sealed class GasCoverage {
        internal struct Span {
            internal readonly int x,y,right;
            internal Span(int x,int y,int right) {
                this.x=x; this.y=y; this.right=right;
            }
        }
        internal readonly List<Span> spans=new List<Span>();
        internal bool[] cells;
        int width,height,x0,y0;
        internal void SetArea(int x,int y,int w,int h) {
            width=w; height=h; x0=x; y0=y;
            int n=w*h;
            if(cells==null || cells.Length<n) cells=new bool[n+n/4];
            else Array.Clear(cells,0,n);
        }
        internal void Collect() {
            spans.Clear();
            for(int y=0;y<height;y++) {
                int row=y*width,x=0;
                while(x<width) {
                    if(!cells[row+x]) { x++; continue; }
                    int start=x++;
                    while(x<width && cells[row+x]) x++;
                    spans.Add(new Span(x0+start,y0+y,x0+x));
                }
            }
        }
    }
}
