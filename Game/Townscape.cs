using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

internal sealed partial class ModelBuilder
{
    private bool _frost,_moving;
    // Y is vertical. A roof is formed by a ridge and two end slopes.
    private void Roof(float x,float y,float z,float sx,float height,float sz,string tone,float hip=.11f)
    {
        var ink=Paint(tone);
        if(_frost)ink=ink.Lerp(new Color("c9cdbf"),.39f);
        float w=sx*.5f,d=sz*.5f,run=w*(1-hip);
        Vector3 a=new(x-w,y,z-d),b=new(x+w,y,z-d),c=new(x+w,y,z+d),e=new(x-w,y,z+d);
        Vector3 m=new(x-run,y+height,z),n=new(x+run,y+height,z);
        Quad(a,b,n,m,ink,1.13f);Quad(m,n,c,e,ink,.88f);
        Tri(a,m,e,ink,1.03f);Tri(b,c,n,ink,.67f);
        Quad(a,e,c,b,ink,.52f);
    }
    // Recessed windows and doors need only their visible face. All other
    // detail, from the platform to the eaves, has solid geometry.
    private void Opening(float x,float y,float z,float width,float height,string ink,bool side=false)
    {
        var start=new Vector3(x,y,z);
        var span=(side?Vector3.Back:Vector3.Right)*width*.5f;
        var up=Vector3.Up*height;
        Quad(start-span,start+span,start+span+up,start-span+up,Paint(ink),side?.78f:.94f);
    }
    private void TurnLot(int begin,float yaw,Vector3 origin,float scale)
    {
        float sn=Mathf.Sin(yaw),cs=Mathf.Cos(yaw);
        for(int i=begin;i<_v.Count;i++)
        {
            var v=_v[i];
            _v[i]=origin+new Vector3(cs*v.X+sn*v.Z,v.Y,cs*v.Z-sn*v.X)*scale;
        }
    }

    private enum Quarter { Gables, Courtyard, Terrace, Block, Taiga }
    private static Quarter Vernacular(Place p)
    {
        if(p.Longitude>100 && p.Latitude>=17 && p.Latitude<49)return Quarter.Courtyard;
        if(p.Longitude< -59 && p.Latitude>23)return Quarter.Block;
        if(p.Latitude>47 && p.Longitude>25)return Quarter.Taiga;
        if(p.Terrain=="沙漠" || p.Latitude is >9 and <40 && p.Longitude>20 && p.Longitude<98)return Quarter.Terrace;
        return Quarter.Gables;
    }
    private static readonly string[] Plaster=["c0ac89","bda37f","cabb9f","af9875","ab8468","a3866c","b9afa0"];
    private static readonly string[] Tile=["8b4931","995f44","744431","685a4f","9e5b3c","5d5753","7e4a3b"];
    private static readonly string[] Slate=["4a5050","535756","4b5553","485059","69635d","56514c"];
    private void House(Random r,Quarter type,bool urban,bool near)
    {
        bool east=type==Quarter.Courtyard;
        bool flat=type==Quarter.Terrace || urban && type==Quarter.Block;
        bool wood=type==Quarter.Taiga && !urban;
        float w=.83f+.39f*r.NextSingle(),d=.56f+.24f*r.NextSingle();
        int levels=urban && !east?r.Next(2,flat?5:4):r.Next(1,east?2:3);
        float wall=.36f*levels+.075f;
        string paint=wood?"937655":east?r.Next(2)==0?"b7a384":"aa9b84":Plaster[r.Next(Plaster.Length)];
        string roof=east || wood || r.Next(5)==1?Slate[r.Next(Slate.Length)]:Tile[r.Next(Tile.Length)];
        Block(0,-.57f,0,w,wall+.57f,d,paint);
        if(!flat)
        {
            if(type==Quarter.Gables || wood)
            {
                var wallPaint=Paint(paint);
                foreach(float x in new[]{-w/2,w/2})
                    Tri(new(x,wall,-d/2),new(x,wall+.27f,0),new(x,wall,d/2),wallPaint,x<0?.83f:.61f);
            }
            Roof(0,wall,0,w+(east?.24f:.12f),east?.23f:.31f,d+(east?.27f:.12f),roof,
                east?.42f:wood || type==Quarter.Gables?0:.38f);
            if(near && east && !_moving)Block(0,wall+.20f,0,w*.79f,.06f,.09f,"87806e");
            // Consume the same draw in either LOD so the following lots
            // keep their positions, types and paint when the camera stops.
            if(near && !east && r.Next(3)==0 && !_moving)Block(-w*.27f,wall+.08f,-d*.2f,.12f,.39f,.13f,"836451");
        }
        else
        {
            Block(0,wall,0,w+.064f,.071f,d+.064f,"716d62");
            if(near && !_moving)Block(-w*.19f,wall+.05f,.054f,w*.4f,.15f,d*.4f,"a49076");
        }
        if(!near || _moving)return;
        for(int story=0;story<levels;story++)
        {
            float sill=.11f+story*.36f;
            Opening(-w*.31f,sill,d*.5f+.009f,.126f,.155f,"413f36");
            Opening(w*.31f,sill,d*.5f+.009f,.126f,.155f,"474439");
            Opening(0,story==0?.01f:sill,d*.5f+.008f,.15f,story==0?.27f:.16f,"524c40");
            Opening(w*.5f+.009f,sill,0,.145f,.16f,"5b5146",true);
        }
    }
    private void Landmark(Quarter style,bool major,bool detail)
    {
        if(style==Quarter.Courtyard)
        {
            Block(0,-.7f,0,1.45f,1.03f,1.18f,"9e9180",.87f);
            int roofs=major?3:2;
            for(int i=0;i<roofs;i++)
            {
                float y=.33f+i*.59f,w=1.4f-.22f*i;
                Block(0,y,0,w*.69f,.39f,w*.61f,"824732");
                if(detail)foreach(int pillar in new[]{-1,0,1})
                    Block(pillar*w*.29f,y,.31f*w,.08f,.4f,.08f,"b89664");
                Roof(0,y+.36f,0,w+.28f,.29f,w+.05f,major?"b28242":"52605a",.54f);
                Block(0,y+.64f,0,w*.61f,.065f,.13f,"e0bd6e");
            }
            return;
        }
        if(style==Quarter.Block)
        {
            Block(0,-.67f,0,1.29f,2.28f,.94f,"bbaa96");
            Block(.03f,1.61f,0,.94f,.95f,.8f,"a5937d");
            Block(.03f,2.56f,0,.69f,.71f,.61f,"cebea2",.68f);
            Rod(new(.03f,3,0),new(.03f,3.86f,0),.15f,"555247",5,.11f);
            if(detail)for(int i=-1;i<=1;i++)for(int story=0;story<5;story++)
                Opening(.21f*i,.27f+story*.27f,.48f,.11f,.14f,"544d43");
            return;
        }
        Block(0,-.65f,0,1.07f,1.53f,.79f,"bdad90");
        Roof(0,.88f,0,1.17f,.36f,.92f,"59605a");
        Block(.32f,-.12f,.085f,.51f,1.86f,.55f,"c5b495");
        Block(.32f,1.74f,.085f,.61f,.12f,.62f,"797264");
        if(detail)Opening(.32f,1.25f,.37f,.17f,.31f,"4a473d");
        if(style is Quarter.Taiga or Quarter.Terrace)
        {
            Rod(new(.32f,1.86f,.08f),new(.32f,2.18f,.08f),.24f,"7b826e",8,1.46f);
            Rod(new(.32f,2.18f,.08f),new(.32f,2.64f,.08f),.35f,"a59961",8,.06f);
            Rod(new(.32f,2.57f,.08f),new(.32f,2.85f,.08f),.034f,"c3aa63",4);
        }
        else Rod(new(.32f,1.84f,.08f),new(.32f,major?3.05f:2.75f,.08f),.42f,"53605c",4,.02f);
    }

    private void Foundry(bool detail)
    {
        Block(0,-.56f,0,1.44f,1.21f,.93f,"946047");
        for(int i=-1;i<=1;i++)
            Roof(0,.65f,i*.307f,1.49f,.19f,.32f,"6a6961",0);
        for(int k=0;k<2;k++)
        {
            float x=-.52f+k*.42f,h=k==0?2.29f:1.82f;
            Rod(new(x,.6f,-.25f),new(x,h,-.25f),.143f,"92583f",7,.64f);
            Rod(new(x,h-.14f,-.25f),new(x,h,-.25f),.109f,"484443",7);
            if(!detail)continue;
            Rod(new(x,h-.38f,-.25f),new(x,h-.28f,-.25f),.112f,"cec3a6",7);
        }
        if(detail)for(int j=-3;j<=3;j++)Opening(j*.19f,.19f,.474f,.128f,.31f,"383b38");
    }
    private void Warehouse(bool detail)
    {
        Block(0,-.55f,0,1.52f,1.15f,.76f,"988464");
        Roof(0,.6f,0,1.65f,.27f,.94f,"4d5757",.18f);
        Block(0,-.24f,.51f,1.68f,.35f,.39f,"776b55");
        if(!detail)return;
        for(int j=-1;j<2;j++)
        {
            Opening(j*.47f,.10f,.387f,.32f,.44f,"433f34");
            Block(j*.49f,.11f,.5f,.18f,.16f,.19f,"b4915e");
        }
    }

    // Project a small contact shadow down onto the same triangulated
    // surface as the relief. Offset both ends with the slope, not a billboard.
    private void ShadeLot(WarTable table,float x,float z,float radius,float length)
    {
        Vector3 Pt(float a,float b)
        {
            float u=x+a*radius+b*length*.64f,v=z+b*length*.48f-a*radius;
            return new(u,table.Ground(u,v)+.046f,v);
        }
        var center=Pt(0,.24f);
        var ink=Paint("111416ae");
        var feather=Paint("10131100");
        var start=Pt(0,-.59f);
        var prev=start;
        for(int j=1;j<=8;j++)
        {
            float theta=j*(Mathf.Pi/4);
            var next=j==8?start:Pt(.58f*Mathf.Sin(theta),.35f-.94f*Mathf.Cos(theta));
            Tri(center,prev,next,ink);
            _c[^2]=_c[^1]=feather;
            prev=next;
        }
    }
    private static bool Land(WarTable surface,Place p,float x,float z)
    {
        int id=surface.Id((int)x,(int)z);
        return id>0 && (id==p.Id || Map[id].Hub==p.Id);
    }

    public static (ArrayMesh? Mesh,Vector3? Plume) Settlement(WarTable table,Place p,int size,bool detailed,bool works,bool depot,bool winter,bool moving)
    {
        var b=new ModelBuilder{_frost=winter,_moving=moving};
        bool ornaments=detailed && !moving;
        var shade=new ModelBuilder();
        var style=Vernacular(p);
        var r=new Random(p.Id*191+731);
        float angle=(r.NextSingle()-.5f)*1.4f;
        float scale=size>=2?1.08f:1.03f;
        int radius=size==3?3:size==2?2:1;
        bool landmark=size>=2 && p.IsHub;
        Vector3? chimney=null;
        bool hasLandmark=false,hasDepot=false;
        var lots=new List<(int x,int z,float d)>();
        for(int z=-radius;z<=radius;z++)
        for(int x=-radius;x<=radius;x++)
        {
            float d=x*x+1.14f*z*z;
            if(d>(radius+.52f)*(radius+.52f))continue;
            lots.Add((x,z,d+r.NextSingle()*.31f));
        }
        foreach(var (x,z,d) in lots.OrderBy(l=>l.d))
        {
            if(d>1.68f && r.NextSingle()<(size<2?.57f:.16f))continue;
            if(!detailed && d>4.2f)continue;
            float sx=x*1.57f+(r.NextSingle()-.5f)*.24f;
            float sz=z*1.29f+(r.NextSingle()-.5f)*.24f;
            var point=new Vector2(sx,sz).Rotated(-angle)*scale;
            float mx=p.X+point.X-radius*.6f,mz=p.Y+point.Y-radius*.49f;
            if(!Land(table,p,mx,mz) || table.Id((int)(mx+.6f),(int)(mz+.42f))==0 ||
                table.Id((int)(mx-.6f),(int)(mz-.42f))==0)continue;
            float floor=table.Ground(mx,mz);
            float cross=Math.Abs(table.Ground(mx+.67f,mz)-table.Ground(mx-.67f,mz))+
                Math.Abs(table.Ground(mx,mz+.44f)-table.Ground(mx,mz-.44f));
            if(cross>.87f)continue;
            int first=b._v.Count;
            float turn=angle,shadow=1.12f;
            if(landmark && !hasLandmark)
            {
                b.Landmark(style,size==3,ornaments);hasLandmark=true;shadow=2.1f;
            }
            else if(works && chimney==null && (d>1.2f || size==0))
            {
                b.Foundry(ornaments);
                var offset=new Vector3(-.52f,2.29f,-.25f).Rotated(Vector3.Up,turn)*scale;
                chimney=new Vector3(mx,floor,mz)+offset;
                shadow=1.57f;
            }
            else if(depot && !hasDepot)
            {
                b.Warehouse(ornaments);hasDepot=true;
            }
            else if(size==0)continue;
            else
            {
                if(style!=Quarter.Courtyard && r.Next(8)==0)turn+=Mathf.Pi*.5f;
                b.House(r,style,size>=2 && d<4.1f,detailed);
            }
            b.TurnLot(first,turn,new(mx,floor,mz),scale);
            if(ornaments)shade.ShadeLot(table,mx,mz,.93f*scale,shadow*scale);
        }
        if(b._v.Count==0)return (null,null);
        var mesh=b.Make();
        if(ornaments)shade.Surface(mesh,true);
        return (mesh,chimney);
    }
}
