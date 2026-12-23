using Godot;

namespace IronFront.Game;

public sealed partial class FieldStage
{
    // Seconds since the last discharge feed the weapon, projectile and
    // impact together. Advancing and covering files take alternate turns.
    private readonly record struct Drill(float Age,float Kneel,float Duck,float Recover,
        bool Automatic=false,float Bound=0,float Step=0,float LeadFoot=0,float TrailFoot=0,
        float LeadRise=0,float TrailRise=0,bool PreviousRound=false);

    private Drill Volley(float phase,bool loaded,bool guard=false,bool automatic=false)
    {
        float period=automatic?2.34f:guard?2.57f:2.09f;
        float t=Cycle(_time/period+phase)*period;
        float age=automatic && t>.52f?t-.52f:automatic && t>.26f?t-.26f:t;
        float down=Mathf.SmoothStep(.26f,.87f,age)*Mathf.SmoothStep(0,.57f,period-t);
        float kneel=guard?.79f+.21f*down:automatic?1:.97f-.43f*down;
        float duck=guard?down:automatic?.28f*down:.38f*down;
        return new(loaded?age:10,kneel,duck,loaded?down:1,automatic,PreviousRound:automatic && t>.26f);
    }

    private Drill Advance(float phase,int file,bool loaded)
    {
        const float period=4.36f;
        float t=Cycle(_time/period+phase+file*.5f)*period;
        float travel=Mathf.Clamp((t-.24f)/.93f,0,1)-Mathf.Clamp((t-2.62f)/.93f,0,1);
        float reach=Mathf.SmoothStep(0,1,travel);
        float lead=Mathf.SmoothStep(0,.56f,travel),trail=Mathf.SmoothStep(.44f,1,travel);
        float step=Mathf.Sin(travel*Mathf.Pi);
        float settle=Mathf.SmoothStep(.76f,1.39f,t)*(1-Mathf.SmoothStep(2.39f,2.86f,t));
        float low=Mathf.SmoothStep(3.26f,3.84f,t)+1-Mathf.SmoothStep(0,.48f,t);
        float age=t-1.46f;
        if(age<0)age+=period;
        return new(loaded?age:10,.65f*settle+.96f*low,low,
            loaded?1-settle:1,false,reach,step,lead,trail,
            .212f*Mathf.Sin(lead*Mathf.Pi),.206f*Mathf.Sin(trail*Mathf.Pi));
    }

    // Sample the local footprint, never the opposing side of the border.
    // The post is a guaranteed fallback on a one-pixel coastal salient.
    private Vector2 InsidePost(int tile,Vector2 center,Vector2 point)
    {
        if(_map.Id((int)point.X,(int)point.Y)==tile)return point;
        float best=center.DistanceSquaredTo(point);
        var result=center;
        for(int x=-2;x<=2;x++)
        for(int z=-2;z<=2;z++)
        {
            int px=(int)point.X+x,pz=(int)point.Y+z;
            if(_map.Id(px,pz)!=tile)continue;
            var p=new Vector2(Math.Clamp(point.X,px+.14f,px+.86f),Math.Clamp(point.Y,pz+.14f,pz+.86f));
            float d=point.DistanceSquaredTo(p);
            if(d>=best)continue;
            result=p;best=d;
        }
        return result;
    }

    private readonly ArrayMesh _supportGun=ModelBuilder.Rifle(true),_earth=ModelBuilder.FightingPit();

    private void RifleShot(Transform3D weapon,Vector3 mark,Drill drill,float scale)
    {
        var muzzle=weapon*Place(new(drill.Automatic?1.74f:1.486f,.044f,0));
        float age=drill.Age;
        if(age<.115f)
        {
            float heat=1-.63f*age/.115f;
            Show(_fire,muzzle*Stretch(new(.31f,0,0),.54f*heat,.195f*heat,.195f*heat));
            Show(_light,muzzle*Stretch(new(.23f,0,0),.48f*heat,.142f*heat,.142f*heat));
        }
        if(age<.212f)
        {
            Tracer(muzzle.Origin,mark,age/.212f,1.26f*scale,true);
            if(_map.Zoom>6)Show(_white,muzzle*Place(new(.37f+age,age,.023f),.12f+age*.91f));
        }
        if(_map.Zoom<=5.43f)return;
        if(age>=.212f)Strike(age);
        // Dust from the previous round can still be in the air when
        // the gunner fires the next shot in this short burst.
        if(drill.PreviousRound && age<.31f)Strike(age+.26f);

        void Strike(float t)
        {
            float u=(t-.212f)/.358f;
            var grit=mark+new Vector3(.25f*u,.63f*u,.13f*u)*scale;
            if(u<.26f)Show(_light,Stretch(mark,.141f*scale,.217f*scale,.141f*scale));
            Show(_dust,Place(grit,(.14f+.33f*Mathf.Sin(u*Mathf.Pi))*scale));
        }
    }

    private void Infantry(ServiceKit kit,Transform3D anchor,Formation group,Contact contact,
        Vector2 objective,float phase,bool loaded)
    {
        int tile=group.Unit.At;
        bool guard=tile==contact.Battle.To;
        bool support=contact.Shared && contact.Line.Role=="support";
        float scale=anchor.Basis.X.Length();
        var forward=group.Position.DirectionTo(objective);
        var side=new Vector2(-forward.Y,forward.X);
        var other=objective;
        int otherTile=guard?contact.Battle.From:contact.Battle.To;
        if(guard && contact.Shared)
        {
            // Turn the outside rifle towards an actual second approach, if
            // visible. Unseen regiments cannot attract a tracing round.
            foreach(var column in _columns)
                if(column.Battle==contact.Battle && column.Unit.At!=tile && column.Unit.At!=otherTile)
                {
                    other=column.Position;
                    otherTile=column.Unit.At;
                    break;
                }
        }
        int count=_map.Zoom<3.84f?1:_map.Zoom<5.66f?2:3;
        int flank=(other-objective).Dot(side)<0?1:2;
        for(int i=0;i<count;i++)
        {
            bool bound=!guard && !support && i<2;
            float stagger=phase+i*.694f;
            var drill=bound?Advance(phase,i,loaded):Volley(stagger,loaded,guard,support && i==0);
            int lane=guard && count==2 && i==1?flank:i;
            var offset=guard?
                lane switch {0=>new Vector2(.16f,0),1=>new(-.39f,-1.16f),_=>new(-.31f,1.19f)}:
                support?i switch {0=>new Vector2(.57f,.01f),1=>new(-.42f,-1.09f),_=>new(-.59f,1.1f)}:
                i switch {0=>new Vector2(-.26f,-.58f),1=>new(-.29f,.64f),_=>new(-1.23f,-.07f)};
            var desired=group.Position+scale*(forward*offset.X+side*offset.Y);
            var foot=InsidePost(tile,group.Position,desired);
            if(bound)
            {
                var front=InsidePost(tile,group.Position,desired+forward*(1.13f*scale));
                float stride=foot.DistanceTo(front)/scale;
                foot=InsidePost(tile,group.Position,foot.Lerp(front,drill.Bound));
                drill=drill with {LeadFoot=(drill.LeadFoot-drill.Bound)*stride,
                    TrailFoot=(drill.TrailFoot-drill.Bound)*stride};
            }
            var center=lane==flank?other:objective;
            int target=lane==flank?otherTile:guard?contact.Battle.From:contact.Battle.To;
            var line=foot.DirectionTo(center);
            float lateral=lane==0?.07f:lane==1?-.86f:.81f;
            var spot=center+scale*(new Vector2(-line.Y,line.X)*lateral-line*(i==1?.39f:.15f));
            var mark=InsidePost(target,center,spot);
            var man=Place(OnGround(foot,.08f),scale,-(mark-foot).Angle());
            if(guard && contact.Shared && contact.Line.DugIn>=.12 && _map.Zoom>5.4f)
            {
                var edge=foot+foot.DirectionTo(mark)*(.82f*scale);
                if(_map.Id((int)edge.X,(int)edge.Y)==tile)
                    Show(_earth,Place(OnGround(edge),scale,-(mark-foot).Angle()));
            }
            Rifleman(kit,man,stagger,false,OnGround(mark,.24f),false,drill);
        }
    }
}
