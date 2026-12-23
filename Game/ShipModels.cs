using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;
namespace IronFront.Game;

internal sealed partial class ModelBuilder
{
    // Ship stations run from the transom (+/-Z beam) to a flared bow on +X.
    // Three continuous rings form the painted waterline, plating and deck.
    private void Shell(bool cargo)
    {
        float[] section=[-3.48f,-3.25f,-2.86f,-2.1f,-1.1f,.8f,1.9f,2.5f,3.09f,3.54f];
        float[] beam=[.11f,.37f,.49f,.54f,.58f,.58f,.53f,.423f,.206f,.015f];
        float freeboard=cargo?.81f:.52f;
        Vector3 Ring(int i,int side,int level)
        {
            float z=side*beam[i]*(cargo?1.08f:.93f);
            float lift=.021f*Mathf.Pow(Math.Max(0,section[i]),2);
            return level switch
            {
                0=>new(section[i]*.943f,-.07f,z*.82f),
                1=>new(section[i]*.968f,.15f,z*.94f),
                _=>new(section[i],freeboard+lift,z)
            };
        }
        for(int n=1;n<section.Length;n++)
        {
            Quad(Ring(n-1,-1,2),Ring(n,-1,2),Ring(n,1,2),Ring(n-1,1,2),Paint(cargo?"a48f6c":"88897f"),1.02f);
            foreach(int side in new[]{-1,1})
            {
                var bottom=Ring(n-1,side,0);
                var middle=Ring(n-1,side,1);
                var top=Ring(n-1,side,2);
                Quad(bottom,Ring(n,side,0),Ring(n,side,1),middle,Paint("7a3b30"),.9f);
                Quad(middle,Ring(n,side,1),Ring(n,side,2),top,Paint(cargo?"313c42":"566972"),side<0?1.1f:.8f);
                Rod(top,Ring(n,side,2),.024f,cargo?"d8c7aa":"abb7b9",4);
            }
        }
    }

    public static ArrayMesh Wharf()
    {
        var b=new ModelBuilder();
        b.Block(-.51f,-.31f,0,2.68f,.68f,3.64f,"756c5c",.97f);
        for(int s=-1;s<=1;s+=2)
        {
            float z=s*.87f;
            b.Block(-1.12f,.344f,z,1.394f,.944f,1.44f,"99775a");
            b.Block(-1.12f,1.28f,z,1.54f,.384f,1.57f,s>0?"576068":"814938",.46f);
            b.Block(-.416f,.389f,z,.054f,.715f,.866f,"3a4140");
            b.Block(-.379f,1.078f,z,.054f,.092f,.922f,"d4be95");
            b.Block(1.43f,.172f,z,1.53f,.178f,.841f,"9b875e");
            for(int i=0;i<3;i++)
            {
                float x=.877f+i*.555f;
                b.Rod(new(x,-.37f,z),new(x,.523f,z),.102f,"403d35",6);
                b.Rod(new(x,.51f,z),new(x,.59f,z),.117f,"d9c197",6);
            }
        }
        b.Block(.05f,.35f,-1.15f,.69f,.45f,.51f,"bb8450");
        b.Rod(new(.25f,.355f,.84f),new(.25f,1.242f,.84f),.224f,"393c3b",7,.74f);
        return b.Make();
    }

    public static ArrayMesh Derrick()
    {
        var b=new ModelBuilder();
        b.Block(-.14f,-.072f,0,.91f,.62f,.88f,"b77b42");
        b.Block(.024f,.207f,0,.649f,.238f,.898f,"323f4a");
        b.Rod(new(-.22f,.41f,0),new(-.391f,1.32f,0),.065f,"815837",5);
        for(int s=-1;s<=1;s+=2)
            b.Rod(new(.132f,.038f,.32f*s),new(1.445f,1.19f,.08f*s),.069f,"d79e5d",5);
        b.Rod(new(-.39f,1.29f,0),new(1.444f,1.18f,0),.026f,"3c4142",4);
        return b.Make();
    }

    public static ArrayMesh Merchant()
    {
        var b=new ModelBuilder();b.Shell(true);
        b.Block(-.36f,.8f,0,1.58f,.42f,1.11f,"d7cba7");
        b.Block(-.28f,1.21f,0,1.7f,.08f,1.2f,"8a755a");
        b.Block(.12f,1.28f,0,.64f,.33f,.91f,"d5cdb4");
        b.Block(.12f,1.6f,0,.78f,.09f,1.09f,"c8b99c");
        b.Block(.454f,1.43f,0,.032f,.12f,.75f,"2f4f5c");
        b.Rod(new(-.61f,1.26f,0),new(-.69f,2.08f,0),.199f,"343e42",10);
        b.Rod(new(-.665f,1.76f,0),new(-.691f,1.96f,0),.208f,"bf5d42",10);
        foreach(int side in new[]{-1,1})
        {
            for(int w=0;w<4;w++)b.Block(-.94f+w*.34f,1.03f,side*.56f,.169f,.12f,.018f,"263e44");
            b.Block(.11f,1.44f,.456f*side,.45f,.1f,.019f,"334f58");
            b.Block(-.61f,1.26f,.492f*side,.68f,.115f,.23f,"c89968",.84f);
            float x=side>0?1.64f:-1.99f;
            b.Block(x-.4f,.84f,0,.52f,.16f,.85f,"776141");
            b.Block(x+.45f,.92f,0,.57f,.14f,.81f,"957d58");
            b.Rod(new(x,.78f,0),new(x,2.13f,0),.045f,"ae8b5d",6,.67f);
            for(int t=-1;t<=1;t+=2)
            {
                var head=new Vector3(x+t*.81f,1.56f,.12f*t);
                b.Rod(new(x,1.04f,0),head,.039f,"bc9e73",5);
                b.Rod(new(x,1.96f,0),head,.011f,"454139",3);
                b.Rod(head,new(head.X,1.17f,head.Z),.013f,"625644",3);
            }
        }
        b.Rod(new(-1.99f,2.08f,0),new(1.64f,2.08f,0),.012f,"474a46",3);
        b.Block(-2.93f,.78f,0,.61f,.22f,.65f,"a19881");
        return b.Make();
    }

    public static ArrayMesh Wash()
    {
        var b=new ModelBuilder();
        for(int side=-1;side<=1;side+=2)
        for(int n=0;n<9;n++)
        {
            Vector3 Edge(int j,float width)
            {
                float t=j/9f;
                return new(3.08f-12.8f*t,.024f,side*(.29f+1.62f*t+.19f*Mathf.Sin(11*t)+width*(.17f+.24f*t)));
            }
            b.Quad(Edge(n,0),Edge(n+1,0),Edge(n+1,1),Edge(n,1),
                new Color(.83f,.97f,1,.72f*(1-n/9f)),1);
        }
        b.Tri(new(-3.1f,.02f,-.29f),new(-3.1f,.02f,.29f),new(-9.7f,.02f,0),new Color(.76f,.91f,.95f,.35f));
        return b.Make(true);
    }
}

public sealed partial class FieldStage
{
    private readonly ArrayMesh _freighter=ModelBuilder.Merchant(),_wash=ModelBuilder.Wash();

    private readonly ArrayMesh _pier=ModelBuilder.Wharf(),_derrick=ModelBuilder.Derrick(),
        _rope=ModelBuilder.Piece(default,Vector3.Down,.026f,"333e41"),
        _load=ModelBuilder.Piece(new(0,-.21f,0),new(0,.21f,0),.326f,"b68344");
    private readonly Dictionary<(int,Vector2,Vector2),(Vector2 coast,float yaw)> _docks=[];

    private void Harbor(int id,Sounding berth,Sounding approach)
    {
        Vector2 point=new((float)berth.X,(float)berth.Y);
        if(!InView(point,75))return;
        var lane=point.DirectionTo(new((float)approach.X,(float)approach.Y));
        if(!_docks.TryGetValue((id,point,lane),out var dock))
        {
            // Find a narrow strip of actual shoreline beside the sea lane.
            // Both the storage yard and the edge of its apron must be land.
            var towardSea=At(id).DirectionTo(point);
            float best=float.PositiveInfinity;
            for(int i=0;i<16;i++)
            {
                var normal=Vector2.Right.Rotated(i*Mathf.Tau/16);
                for(int s=-1;s<=1;s+=2)
                for(float side=2.65f;side<6.25f;side+=.71f)
                for(float d=-4;d<=4;d+=.5f)
                {
                    var p=point+normal.Orthogonal()*(side*s)+normal*d;
                    bool Land(Vector2 at)=>_map.Id((int)at.X,(int)at.Y)==id;
                    if(!Land(p) || !Land(p-normal*1.32f) || !OnWater(p+normal*.98f) || !OnWater(p+normal*2))continue;
                    // Prefer piers outside the fairway even if a closer
                    // bank would fit. Keep the crane off the sailing track.
                    var head=p+normal*1.96f-point;
                    float along=head.Dot(lane);
                    float crossing=along< -1.5f?0:Math.Max(0,2.28f-Math.Abs(head.Cross(lane)));
                    float score=Math.Abs(d)+1.83f*(1-normal.Dot(towardSea))+
                        .36f*Math.Abs(side-4.15f)+.91f*Math.Max(0,along)+2.1f*crossing;
                    if(score<best){best=score;dock=(p,-normal.Angle());}
                }
            }
            _docks[(id,point,lane)]=dock;
        }
        if(dock.coast==default)return;
        var root=Place(OnGround(dock.coast),1.07f,dock.yaw);
        Show(_pier,root);
        var crane=root*Place(new(.25f,1.24f,.84f),1,.56f*Mathf.Sin(.88f*_time+id));
        Show(_derrick,crane);
        var hook=crane*Place(new(1.445f,1.19f,0));
        float descent=.882f+.38f*Mathf.Sin(1.76f*_time+id*2);
        Show(_rope,hook*Stretch(default,1,descent,1));
        Show(_load,hook*Place(new(0,-descent-.17f,0),1,-.29f*_time));
    }

    private void TroopShips(Simulation game)
    {
        if(_map.Zoom<.31f)return;
        int n=0;
        foreach(var nation in game.Active)
        {
            if(game.Player!=null && game.S.Fog && !game.Allies(nation,game.Player))continue;
            foreach(var army in nation.Armies)
            {
                if(army.Convoy is not {} v || HighlightConvoy!=0 && army.Id!=HighlightConvoy)continue;
                var at=v.Position(army,_day);
                var p=new Vector2((float)at.X,(float)at.Y);
                if(!InView(p))continue;
                var heading=(float)at.Bearing;
                float size=Math.Clamp(14.3f/Mathf.Pow(_map.Zoom,.66f),2.1f,9.8f);
                // Keep the fleet in proportion to an inshore leg. The
                // convoy should not span both coasts at the same time.
                var course=v.Course(army);
                float length=(float)course.Length;
                if(HighlightConvoy==army.Id && _map.Zoom>4.7f && _map.Mode==WarTable.NavalMode && course.Points.Length>1)
                {
                    if(v.Diverted==0)Harbor(army.At,course.Points[0],course.Points[1]);
                    Harbor(army.To,course.Points[^1],course.Points[^2]);
                }
                if(v.Track.Length==1)size=Math.Min(size,Math.Max(.98f,Mathf.Sqrt(length/48)));
                // The route follows navigable cells but a decorative model
                // can be wider than the actual channel. Keep the flagship in
                // view by fitting it to the available water at the same station.
                // Only fit escort and wingmen when their whole hulls fit.
                float yaw=heading;
                if(!Pilot(p,yaw,ref size,out var captain))continue;
                ShipAt(captain,yaw,size,army.Id,true);
                int detail=_map.Zoom<1.15?1:Math.Min(3,1+v.Hulls/4);
                if(detail>1)
                {
                    Companion(captain,heading,size,army.Id+11,true,-7.5f,4.5f);
                    if(detail>2)Companion(captain,heading,size,army.Id+22,true,-5.3f,-6.8f);
                    if(game.LocalPower(nation,v.Zone)>.35)
                        Companion(captain,heading,size,army.Id+15,false,5.21f,7.34f);
                }
                if(++n>=9)return;
            }
        }
    }
    private void Companion(Vector2 origin,float angle,float scale,int seed,bool cargo,float ahead,float across)
    {
        float size=scale*(cargo?.91f:.75f);
        var offset=new Vector2(ahead,across).Rotated(angle);
        var location=origin+offset*scale;
        if(!AtWater(location,angle,size))
        {
            // Slide a ship to the next open lane rather than blinking in
            // and out as a lateral slot touches a sandbank.
            if(!Pilot(location,angle,ref size,out location) || size<scale*.65f)return;
        }
        if(origin.DistanceTo(location)>scale*5)ShipAt(location,angle,size,seed,cargo);
    }

    private bool Pilot(Vector2 station,float angle,ref float size,out Vector2 at)
    {
        at=station;
        if(AtWater(at,angle,size))return true;
        // The chart is coarser than the political raster. At a coastal
        // junction a track can graze an individual dry pixel. Keep all
        // corrections within one maritime grid cell. This is a model fitting
        // operation only: arrival, map markers and risks use the actual route.
        var side=new Vector2(-Mathf.Sin(angle),Mathf.Cos(angle));
        float original=size;
        for(float fit=size;fit>=.20f;fit*=.84f)
        {
            if(fit<original && AtWater(at,angle,fit)){size=fit;return true;}
            for(float offset=.65f;offset<=2.65f;offset+=.65f)
            {
                var delta=side*offset;
                if(AtWater(station+delta,angle,fit)){at=station+delta;size=fit;return true;}
                if(AtWater(station-delta,angle,fit)){at=station-delta;size=fit;return true;}
            }
        }
        // A quay can lie right at the end of a channel. Position a smaller
        // inshore vessel just clear of the pier in that case.
        float best=0;
        for(int i=0;i<12;i++)
        {
            var delta=Vector2.Right.Rotated(Mathf.Tau*i/12);
            for(float d=1;d<=3;d++)
            {
                var test=station+delta*d;
                for(float fit=Math.Min(size,1.4f);fit>Math.Max(.18f,best);fit*=.8f)
                {
                    if(!AtWater(test,angle,fit))continue;
                    best=fit;at=test;break;
                }
            }
        }
        size=best;
        return best>0;
    }

    private bool OnWater(Vector2 p)=>p.X>=0 && p.X<Width && p.Y>=0 && p.Y<Height && _map.Id((int)p.X,(int)p.Y)==0;

    private bool AtWater(Vector2 at,float yaw,float size)
    {
        var axis=new Vector2(Mathf.Cos(yaw),Mathf.Sin(yaw))*size;
        if(!OnWater(at) || !OnWater(at-axis*3.52f) || !OnWater(at+axis*3.56f))return false;
        var beam=axis.Orthogonal()*.63f;
        int stations=Math.Clamp((int)Math.Ceiling(size*8),6,64);
        for(int n=1;n<stations;n++)
        {
            float x=7f*n/stations-3.5f;
            var p=at+axis*x;
            var width=beam*(1-.64f*Mathf.SmoothStep(2.26f,3.5f,Math.Abs(x)));
            if(!OnWater(p) || !OnWater(p-width) || !OnWater(p+width))return false;
        }
        return true;
    }

    private float WashLength(Vector2 at,float angle,float scale)
    {
        var axis=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*scale;
        for(float d=3.7f;d<9.9f;d+=.42f)
        {
            var v=at-axis*d;
            var beam=axis.Orthogonal()*(.28f+(3.08f+d)*.15f);
            if(!OnWater(v) || !OnWater(v+beam) || !OnWater(v-beam))return d-.43f;
        }
        return 9.7f;
    }

    private void ShipAt(Vector2 at,float angle,float size,float seed,bool cargo)
    {
        var hull=Place(new Vector3(at.X,.21f,at.Y),size,-angle);
        Ships++;
        var tilt=Place(default,1,0,.052f*Mathf.Sin(1.45f*_time+seed),.021f*Mathf.Sin(1.86f*_time+seed*.57f));
        Show(_shadow,hull*Stretch(default,3.33f,1,.69f));
        float wake=Math.Clamp((WashLength(at,angle,size)+3.08f)/12.78f,.30f,1);
        wake*=.985f+.015f*Mathf.Sin(seed+_time*3.1f);
        Show(_wash,hull*Stretch(new(3.08f*(1-wake),0,0),wake,1,wake));
        Show(cargo?_freighter:_ship,hull*tilt);
        for(int j=0;j<6;j++)
        {
            float u=Cycle(_time*.35f+j/6f+seed*.24f);
            float sizeNow=.16f+.29f*Mathf.Sin(Mathf.Pi*u);
            var smoke=new Vector3((cargo?-.69f:-.53f)-u*3.61f,(cargo?2.04f:1.96f)+u*1.19f,.13f*u*Mathf.Sin(8*u+seed+_time));
            Show(_smoke,hull*tilt*Place(smoke,sizeNow,1.7f*u));
            float z=(.4f+u*1.72f)*wake*(j%2==0?-1:1);
            Show(_foam,hull*Stretch(new(2.41f-u*11*wake,.064f,z),.68f*wake,1,.093f+.13f*u,.13f*Math.Sign(z)));
        }
    }
}
