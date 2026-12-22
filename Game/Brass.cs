using Godot;
using IronFront.Core;

namespace IronFront.Game;

public partial class IronFront
{
    private Texture2D _brassIcons=null!;
    private Texture2D[] _officers=[];
    private Vector2 _hitShift;
    private static readonly Color Iron=new("222626"),Worn=new("45453c"),Copper=new("99805b"),
        Bronze=new("685735"),Inset=new("111519"),Bone=new("e4dcbe");
    private static readonly Color[] Ribbons=[
        new("6fa89c"),new("d0a148"),new("ab6150"),new("839ebe"),new("afa76a"),new("946b9e"),
        new("87b665"),new("c9854e"),new("6ca8b8"),new("a4aaaf"),new("cb7c89"),new("9c937c")
    ];
    private static Color Ribbon(int id)=>id<=0?Line:Ribbons[(id-1)%Ribbons.Length];

    private void Badge(int index,float x,float y,float size,bool hot=false)
    {
        var rect=Rect(x-size*.5f,y-size*.5f,size,size);
        var crop=Rect(index%6*256+1,index/6*256+1,254,254);
        if(size>28)_pen.DrawTextureRectRegion(_brassIcons,Rect(rect.Position.X+1,rect.Position.Y+2,size,size),crop,Op(Black,.67f));
        _pen.DrawTextureRectRegion(_brassIcons,rect,crop,hot?new Color(1.32f,1.25f,1.14f):new Color(.95f,.94f,.90f));
    }
    private void Portrait(Officer commander,Rect2 rect,bool hot=false)
    {
        int pos=commander.Portrait%24;
        var source=Rect(pos%6*256+6,pos/6*256+6,244,244);
        if(rect.Size.X<rect.Size.Y)
        {
            float space=source.Size.X*(1-rect.Size.X/rect.Size.Y);
            source=Rect(source.Position.X+space*.5f,source.Position.Y,244-space,244);
        }
        _pen.DrawTextureRectRegion(_officers[commander.Portrait/24],rect,source,hot?new Color(1.2f,1.14f,1.06f):Colors.White);
        _pen.DrawTextureRect(_bottom,rect,false,Op(White,.42f));
        _pen.DrawRect(rect,Op(Black,.81f),false,1);
    }
    private void Bolt(float x,float y)
    {
        Dot(x,y+1,2.7f,Black);Dot(x,y,2.1f,Copper);
        Stroke(x-1,y+1,x+1,y-1,Iron,1);
    }
    private void Casting(float x,float y,float w,float h,Color? baseColor=null,bool rivets=false)
    {
        Box(x+2,y+3,w,h,Op(Black,.47f));
        Bevel(x,y,w,h,baseColor??Iron,Black);
        _pen.DrawTextureRect(_grain,Rect(x+1,y+1,w-2,h-2),true,Op(White,.043f));
        Frame(x+2,y+2,w-4,h-4,Op(Copper,.58f));
        Box(x+3,y+3,w-6,1,Op(Black,.78f));
        if(!rivets)return;
        Bolt(x+7,y+7);Bolt(x+7,y+h-7);
        Bolt(x+w-7,y+7);Bolt(x+w-7,y+h-7);
    }
    private void ToggleDesk(string name,int tab=0)
    {
        if(_panel==name && _tab==tab){Panel("");return;}
        Panel(name);_tab=tab;
    }
    private bool Medallion(float x,float y,float width,float height,int index,string title,Action? open,
        string hint,bool active=false,Action? right=null,float badge=28)
    {
        bool hot=HitArea(Rect(x,y,width,height),title,open,hint,right);
        var tone=active?Bronze:hot?Worn:new Color("2c3130");
        Bevel(x,y,width,height,tone,active || hot?Copper:Black,active);
        if(active)Box(x+2,y+height-3,width-4,2,Gold);
        if(hot)Frame(x+2,y+2,width-4,height-4,Op(Paper,.44f));
        Badge(index,x+width/2,y+height/2-(active?0:1),badge,hot);
        return hot;
    }
    private void RankPips(float x,float y,int rank)
    {
        for(int j=0;j<rank;j++)
        {
            float dx=x+9*(j-(rank-1)*.5f);
            Star(dx,y+1,5.4f,Black);Star(dx,y,4.6f,Gold);
        }
    }
}
