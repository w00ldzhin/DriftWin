using System;

// Replay the prototype's initial camera anchor. Never move a physical pointer.
public sealed class LabMap {
    readonly int x, y, w, h, dw, dh;
    public LabMap(int left,int top,int width,int height,int percent)
        :this(left,top,width,height,percent,width,height){}
    public LabMap(int left,int top,int width,int height,int percent,int textureWidth,int textureHeight) {
        x=left; y=top; w=width; h=height;
        dw=(int)Math.Round(textureWidth*percent/100.0,MidpointRounding.AwayFromZero);
        dh=(int)Math.Round(textureHeight*percent/100.0,MidpointRounding.AwayFromZero);
        if(dw<=0 || dh<=0) throw new ArgumentOutOfRangeException();
    }
    public int[] Project(int sx,int sy) {
        if(sx<x || sy<y || sx>=x+w || sy>=y+h) return null;
        return new[]{28+Math.Min(dw-1,(int)Math.Round((sx-x)*(double)dw/w)),
                     76+Math.Min(dh-1,(int)Math.Round((sy-y)*(double)dh/h))};
    }
    public int[] Source(int u,int v) {
        if(u<28 || v<76 || u>=28+dw || v>=76+dh) return null;
        return new[]{x+(u-28)*w/dw,y+(v-76)*h/dh};
    }
}
