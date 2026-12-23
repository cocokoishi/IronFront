using Godot;
using IronFront.Core;
using System.Buffers;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

// A field of distances to the closest change of control. The lookup atlas
// contains very small manoeuvre cells. Even the third or fourth neighbour
// can contribute to a thick border where several small cells meet.
internal sealed class FrontierDistance(byte[] cells)
{
    private const int Side=512,Across=Width/Side,Pages=Across*(Height/Side);
    private const int Padding=13,Grid=Side+Padding*2,Size=Side+2;
    private readonly List<int>?[] _pages=new List<int>?[Map.Length];
    private readonly byte[] _owner=new byte[Map.Length];
    private readonly bool[] _stale=new bool[Pages];
    private bool _born;
    internal Texture2DArray Texture { get; }=new();

    internal void Refresh(byte[] palette)
    {
        bool dirty=false;
        for(int id=1;id<_owner.Length;id++)
        {
            byte tag=palette[4*id+3];
            if(_owner[id]==tag)continue;
            _owner[id]=tag;dirty=true;
            if(_pages[id] is {} list)foreach(int page in list)_stale[page]=true;
        }
        if(!dirty && _born)return;
        var initial=new Godot.Collections.Array<Image>();
        var pool=ArrayPool<byte>.Shared;
        byte[] owners=pool.Rent(Grid*Grid),distance=pool.Rent(Grid*Grid),outlines=pool.Rent(Size*Size);
        try
        {
            for(int page=0;page<Pages;page++)
            {
                if(_born && !_stale[page])continue;
                Survey(page,owners,distance,outlines);
                using var image=Image.CreateFromData(Size,Size,false,Image.Format.R8,outlines.AsSpan(0,Size*Size).ToArray());
                if(_born)Texture.UpdateLayer(image,page);
                else initial.Add(image);
            }
            if(!_born && Texture.CreateFromImages(initial)!=Error.Ok)
                throw new InvalidOperationException("国境距离场纹理创建失败");
            initial.Clear();_born=true;
            Array.Clear(_stale);
        }
        finally {pool.Return(owners);pool.Return(distance);pool.Return(outlines);}
    }

    private void Survey(int page,byte[] masks,byte[] d,byte[] output)
    {
        int ox=page%Across*Side-Padding,oy=page/Across*Side-Padding;
        byte first=0;bool uniform=true;
        for(int y=0;y<Grid;y++)
        {
            int row=Math.Clamp(y+oy,0,Height-1)*Width;
            int last=-1;
            for(int x=0;x<Grid;x++)
            {
                int src=(row+((x+ox+Width)%Width))*2;
                int id=cells[src]+(cells[src+1]<<8);
                if(!_born && id!=0 && id!=last)
                {
                    var list=_pages[id]??=[];
                    if(list.Count==0 || list[^1]!=page)list.Add(page);
                    last=id;
                }
                byte t=masks[y*Grid+x]=_owner[id];
                if(x+y==0)first=t;
                else if(first!=t)uniform=false;
            }
        }
        if(uniform){Array.Fill(output,(byte)255,0,Size*Size);return;}
        // Two chamfer passes in sixteenths of a map texel. Include a
        // halo on every page so filtering across the join is seamless.
        Array.Fill(d,(byte)255,0,Grid*Grid);
        for(int y=1;y<Grid-1;y++)
        for(int k=y*Grid+1,end=k+Grid-2;k<end;k++)
        {
            byte m=masks[k];
            if(m!=masks[k-1] || m!=masks[k-Grid] || m!=masks[k+1] || m!=masks[k+Grid])d[k]=8;
            else
            {
                int axial=Math.Min(d[k-1],d[k-Grid])+16;
                int diag=Math.Min(d[k-Grid-1],d[k-Grid+1])+23;
                d[k]=(byte)Math.Min(255,Math.Min(axial,diag));
            }
        }
        for(int y=Grid-2;y>0;y--)
        for(int k=y*Grid+Grid-2;k>y*Grid;k--)
        {
            int axial=Math.Min(d[k+1],d[k+Grid])+16;
            int diag=Math.Min(d[k+Grid-1],d[k+Grid+1])+23;
            d[k]=(byte)Math.Min(d[k],Math.Min(axial,diag));
        }
        for(int y=0;y<Size;y++)
        for(int x=0;x<Size;x++)
        {
            int k=(y+Padding-1)*Grid+x+Padding-1;
            int direct=d[k-1]+d[k+1]+d[k-Grid]+d[k+Grid];
            int diag=d[k-Grid-1]+d[k-Grid+1]+d[k+Grid-1]+d[k+Grid+1];
            output[y*Size+x]=(byte)((4*d[k]+2*direct+diag+8)/16);
        }
    }
}
