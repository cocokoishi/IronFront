using Godot;
namespace IronFront.Game;

internal sealed partial class ModelBuilder
{
    // Each flexible part is a unit-length mesh along X. The skeleton supplies
    // its exact shoulder/elbow or elbow/wrist endpoints on each pose.
    public static ArrayMesh Sleeve(string paint,bool upper)
    {
        var b=new ModelBuilder();
        b.Rod(new(-.07f,0,0),new(1.06f,0,0),upper?.137f:.114f,paint,7,upper?.87f:.78f);
        if(!upper)b.Rod(new(.77f,0,0),new(.93f,0,0),.101f,"554b36",7);
        return b.Make();
    }

    public static ArrayMesh FightingPit()
    {
        var b=new ModelBuilder();
        b.Block(.081f,-.138f,0,.81f,.49f,1.42f,"68593a",.68f);
        b.Block(.042f,.306f,-.316f,.42f,.154f,.75f,"978460",.78f);
        b.Block(.017f,.297f,.385f,.407f,.149f,.623f,"86714c",.81f);
        b.Rod(new(-.24f,.22f,-.61f),new(-.26f,.21f,.58f),.097f,"51412d",6,.92f);
        return b.Make();
    }

    public static ArrayMesh Rifle(bool automatic=false)
    {
        var b=new ModelBuilder();
        b.Block(.16f,-.108f,0,.33f,.157f,.108f,"684930",.93f);
        b.Rod(new(.232f,-.031f,0),new(1.13f,.006f,0),.062f,"765036",6,.86f);
        b.Rod(new(.279f,.044f,0),new(1.488f,.044f,0),.038f,"27302e",7,.91f);
        b.Block(.496f,-.143f,0,.159f,.162f,.092f,"42392a");
        b.Block(1.397f,.063f,0,.04f,.061f,.052f,"182522");
        if(automatic)
        {
            // A squad light machine gun with a curved top magazine, jacket
            // and folded bipod. Keep the rifle's grip and stock geometry.
            b.Block(.56f,-.091f,0,.46f,.226f,.167f,"444844");
            b.Block(.52f,.113f,0,.23f,.249f,.115f,"323935",.94f);
            b.Block(.49f,.356f,0,.193f,.114f,.11f,"424841");
            b.Rod(new(.79f,.044f,0),new(1.738f,.044f,0),.074f,"3d433f",6,.64f);
            foreach(int side in new[]{-1,1})
                b.Rod(new(1.29f,.035f,side*.047f),new(.743f,-.134f,side*.107f),.029f,"30362e",5);
        }
        b.Rod(new(.388f,.048f,0),new(.386f,.074f,.106f),.022f,"272823",5);
        foreach(var x in new[]{.334f,.712f})b.Rod(new(x,-.049f,-.056f),new(x,-.049f,.056f),.083f,"be9473",7);
        return b.Make();
    }

    // Top and bottom runs slide in opposite directions by one track pitch.
    // The looped mesh is reused on both tracks of every tank.
    public static ArrayMesh Treads(bool top)
    {
        var b=new ModelBuilder();
        for(int i=0;i<18;i++)
        for(int s=-1;s<=1;s+=2)
            b.Block((i-8.5f)*.211f,top?.745f:.014f,s*.91f,.134f,top?.075f:.114f,.60f,top?"484a43":"40423b");
        return b.Make();
    }

    public static ArrayMesh Hubs(bool truck)
    {
        var b=new ModelBuilder();
        float width=truck?1.075f:1.303f;
        for(int s=-1;s<=1;s+=2)
        for(int k=0;k<4;k++)
        {
            float t=k*Mathf.Pi*.5f;
            b.Rod(new(0,0,width*s),new(.146f*Mathf.Cos(t),.146f*Mathf.Sin(t),width*s),
                .024f,truck?"b9b090":"494938",4);
        }
        return b.Make();
    }

    public static ArrayMesh Streamer(string color)
    {
        var b=new ModelBuilder();
        var ink=new Color(color);
        Vector3 upper=default,lower=new(0,-.39f,0),fold=new(.91f,-.2f,.12f);
        b.Quad(upper,lower,new(1.35f,-.394f,.18f),fold,ink,.91f);
        b.Tri(upper,fold,new(1.38f,0,.18f),ink,1.09f);
        return b.Make();
    }

    public static ArrayMesh Pennant(string tag,string color,int strip)
    {
        var b=new ModelBuilder();
        const string white="eee6cd",red="bb4335",blue="284a79";
        void Band(float top,float bottom,string shade,float inset=0)
            => b.Block(.112f,-.66f*bottom,0,.228f,.66f*(bottom-top),.026f+inset,shade);
        switch(tag)
        {
            case "POL":Band(0,.5f,white);Band(.5f,1,red);break;
            case "GER":Band(0,.33f,"222425");Band(.33f,.67f,white);Band(.67f,1,red);break;
            case "FRA":case "ITA":
                Band(0,1,strip<2?tag=="FRA"?blue:"476f49":strip>2?red:white);break;
            case "USA":
                for(int i=0;i<7;i++)Band(i/7f,(i+1)/7f,i%2==0?red:white);
                if(strip<2)Band(0,.55f,blue,.012f);
                break;
            case "ENG":
                Band(0,1,strip==2?red:blue);
                if(strip!=2){Band(.32f,.68f,white,.011f);Band(.39f,.61f,red,.018f);}
                break;
            case "JAP":
                Band(0,1,white);
                if(strip==2)b.Rod(new(.108f,-.33f,-.034f),new(.108f,-.33f,.034f),.191f,red,12);
                break;
            case "CHI":case "SOV":case "PRC":
                Band(0,1,red);
                if(tag=="CHI" && strip<2)Band(0,.52f,blue,.012f);
                if(strip==1)b.Rod(new(.048f,-.161f,-.029f),new(.048f,-.161f,.029f),.083f,
                    tag=="CHI"?white:"e4bd56",7);
                break;
            default:
                Band(0,1,color);Band(.02f,.084f,white,.01f);Band(.916f,.98f,"d2ab6c",.01f);
                break;
        }
        return b.Make();
    }
}
