using Godot;

namespace IronFront.Game;

// The same local axes are used by the airframe, propeller shafts and tracer
// origins. The smaller airframe has a single inline engine. The larger one
// carries its engines in nacelles with room for a glazed nose and ventral bay.
internal sealed partial class ModelBuilder
{
    internal static ArrayMesh Aircraft(string tag,bool twin,string national)
    {
        var b=new ModelBuilder();
        var (paint,patch,trim)=tag switch
        {
            "GER"=>("727f82","435155","e8b043"),
            "POL"=>("8b825d","56533a","d8cfac"),
            "SOV" or "PRC"=>("889064","48563d","d9c792"),
            "CHI" or "YUE" or "SIC" or "GXC" or "SHX"=>("748161","485942","ccd5c1"),
            "ENG"=>("7c7659","495644","cfb78c"),
            "FRA"=>("688291","4a5558","b43c35"),
            "USA"=>("91977b","525c48","e4ce6b"),
            "JAP"=>("d3d3ba","617364","cc993a"),
            "ITA"=>("bba16e","6a6545","f2e1bc"),
            _=>("889181","4d5a51",national)
        };
        const string metal="384544",glass="446175";
        // Fuselage stations from tail to spinner. The separate cowling ring
        // makes the forward end legible even on an edge-on banking pass.
        b.Rod(new(-2.25f,.08f,0),new(-1.43f,.042f,0),.074f,paint,9,2.22f);
        b.Rod(new(-1.43f,.042f,0),new(-1.22f,.027f,0),.168f,trim,9,1.17f);
        b.Rod(new(-1.22f,.027f,0),new(-.12f,0,0),.197f,paint,9,1.68f);
        b.Rod(new(-.12f,0,0),new(.86f,0,0),.333f,patch,9,.96f);
        if(twin)
        {
            b.Rod(new(.86f,0,0),new(1.52f,0,0),.32f,paint,9,.82f);
            b.Rod(new(1.52f,0,0),new(1.83f,0,0),.262f,glass,9,.51f);
            b.Rod(new(1.83f,0,0),new(1.91f,0,0),.133f,"89acba",9,.24f);
            b.Block(.09f,-.351f,0,1.53f,.127f,.33f,metal);
        }
        else
        {
            b.Rod(new(.86f,0,0),new(1.47f,0,0),.318f,paint,9,.8f);
            b.Rod(new(1.47f,0,0),new(1.62f,0,0),.26f,metal,9,.91f);
            b.Rod(new(1.63f,0,0),new(1.91f,0,0),.212f,trim,9,.2f);
            b.Block(.69f,-.375f,0,.74f,.18f,.326f,metal);
        }
        b.Rod(new(-.71f,.178f,0),new(-.06f,.303f,0),.107f,glass,7,2.08f);
        b.Rod(new(-.06f,.303f,0),new(.32f,.273f,0),.222f,glass,7,.9f);
        b.Rod(new(.32f,.273f,0),new(.51f,.188f,0),.204f,"94bccb",7,.53f);
        b.Rod(new(-.118f,.312f,0),new(-.065f,.321f,0),.23f,paint,8);
        b.Rod(new(-.49f,.38f,0),new(-.56f,.74f,0),.023f,metal,5);
        b.Rod(new(-.56f,.72f,0),new(-1.99f,.72f,0),.009f,metal,4);
        b.Block(-1.954f,.15f,0,.738f,.597f,.087f,patch,.56f);
        b.Block(-1.954f,.728f,0,.428f,.106f,.062f,trim,.76f);

        float span=twin?3.27f:2.62f;
        for(int side=-1;side<=1;side+=2)
        {
            Vector3 P(float x,float z,float rise=0)=>new(x,.019f+.051f*z+rise,side*z);
            Color wing=new(paint),camouflage=new(patch);
            // A narrow aileron and rolled leading edge on a tapered, cambered wing.
            Vector3 a=P(-.591f,0),c=P(1.03f,0),d=P(.662f,span-.26f),e=P(.49f,span),f=P(-.089f,span);
            b.Quad(a,c,d,f,wing,1.04f);
            b.Tri(d,e,f,wing,1.04f);
            b.Quad(c,d,d+Vector3.Down*.063f,c+Vector3.Down*.171f,camouflage,.79f);
            b.Quad(c+Vector3.Down*.171f,d+Vector3.Down*.063f,f,a,new("94a0a0"),.73f);
            b.Quad(a,P(-.36f,0,.014f),P(.063f,span,.014f),f,camouflage,.93f);
            b.Quad(P(-.41f,.09f,.017f),P(.43f,.12f,.017f),P(.816f,1.18f,.017f),
                P(.212f,1.02f,.017f),camouflage,1.04f);
            b.Quad(P(-2.251f,.013f,.129f),P(-1.393f,0,.129f),P(-1.891f,.972f,.13f),
                P(-2.227f,.94f,.13f),wing,1.11f);
            b.Quad(P(-2.251f,.013f,.14f),P(-2.084f,0,.14f),P(-2.13f,.94f,.14f),
                P(-2.227f,.94f,.14f),camouflage,1);
            b.Rod(P(.534f,span-.19f),P(.61f,span-.15f),.046f,side==1?"72c398":"c55043",6);
            if(twin)
            {
                b.Rod(new(-.776f,-.04f,side*1.087f),new(.88f,0,side*1.087f),.124f,patch,8,2.04f);
                b.Rod(new(.88f,0,side*1.087f),new(1.15f,0,side*1.087f),.26f,metal,8);
                b.Rod(new(1.18f,0,side*1.087f),new(1.38f,0,side*1.087f),.154f,trim,7,.33f);
            }
            else
            {
                b.Rod(P(.68f,.873f),P(1.18f,.873f),.041f,metal,5);
                b.Block(1.11f,.083f,.248f*side,.474f,.068f,.127f,metal);
            }
            b.Insignia(P(.258f,span*.729f,.036f),side,tag,national);
        }
        return b.Make();
    }

    // These are simplified identification marks painted into the wing mesh,
    // including the dihedral. There is no texture atlas or per-plane material.
    private void Insignia(Vector3 center,int side,string tag,string national)
    {
        const string linen="fff2ce",red="bb3329",blue="204579";
        Vector3 Spot(float x,float z,float height)=>center+new Vector3(x,height+.051f*z,side*z);
        void Badge(float radius,float y,string tint,int tips=0,float inner=.44f)
        {
            var ink=new Color(tint);
            int segments=tips==0?16:tips*2;
            Vector3 Edge(int i)
            {
                float arm=tips>0 && i%2!=0?radius*inner:radius;
                float theta=i*Mathf.Tau/segments;
                return Spot(arm*Mathf.Cos(theta),arm*Mathf.Sin(theta),y);
            }
            for(int i=0;i<segments;i++)Tri(Spot(0,0,y),Edge(i),Edge(i+1),ink);
        }
        void Cross(float half,float width,float lift,string tint)
        {
            Quad(Spot(-half,-width,lift),Spot(-half,width,lift),Spot(half,width,lift),Spot(half,-width,lift),new(tint),1);
            Quad(Spot(-width,-half,lift),Spot(-width,half,lift),Spot(width,half,lift),Spot(width,-half,lift),new(tint),1);
        }
        switch(tag)
        {
            case "POL":
                for(int i=-1;i<=0;i++)
                for(int j=-1;j<=0;j++)
                {
                    float x=i*.28f,z=j*.28f;
                    Quad(Spot(x,z,0),Spot(x+.28f,z,0),Spot(x+.28f,z+.28f,0),Spot(x,z+.28f,0),
                        new(i==j?red:linen),1);
                }
                break;
            case "GER":Cross(.338f,.123f,0,linen);Cross(.343f,.068f,.018f,"1b2227");break;
            case "ENG":Badge(.342f,0,blue);Badge(.218f,.015f,linen);Badge(.123f,.031f,red);break;
            case "FRA":Badge(.339f,0,red);Badge(.239f,.015f,linen);Badge(.123f,.031f,blue);break;
            case "USA":Badge(.344f,0,"183353");Badge(.322f,.016f,linen,5);break;
            case "SOV":case "PRC":Badge(.372f,0,linen,5);Badge(.302f,.015f,red,5);break;
            case "CHI":case "YUE":case "SIC":case "GXC":case "SHX":
                Badge(.347f,0,blue);Badge(.282f,.017f,linen,12,.52f);break;
            case "JAP":Badge(.307f,0,"bd2b28");break;
            default:Badge(.313f,0,"223039");Badge(.255f,.016f,linen);Badge(.18f,.03f,national);break;
        }
    }
}
