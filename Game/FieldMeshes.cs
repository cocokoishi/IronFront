using Godot;

namespace IronFront.Game;

// Local coordinates face along +X. Animated components have independent
// origins at their actual hinges, axle centres and gun trunnions.
internal sealed partial class ModelBuilder
{
    public static ArrayMesh Disc(string color)
    {
        var b=new ModelBuilder();
        for(int k=0;k<24;k++)
        {
            Vector3 Point(int index)=>Vector3.Right.Rotated(Vector3.Up,Mathf.Tau*index/24);
            var a=Point(k);var d=Point(k+1);
            var ink=new Color(color);
            b.Tri(default,a*.69f,d*.69f,ink);
            b.Quad(a*.69f,d*.69f,d,a,new(ink.R,ink.G,ink.B,ink.A*.44f),1);
        }
        return b.Make(true);
    }

    public static ArrayMesh Puff(string tint)
    {
        var b=new ModelBuilder();
        for(int i=0;i<7;i++)
        {
            float a=i*Mathf.Tau/7, c=(i+1)*Mathf.Tau/7;
            var start=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            var end=new Vector3(Mathf.Cos(c),0,Mathf.Sin(c));
            var ink=new Color(tint);
            b.Tri(Vector3.Down,start,end,ink,.72f);
            b.Quad(start,end,end*.74f+Vector3.Up*.61f,start*.74f+Vector3.Up*.61f,ink,.87f);
            b.Tri(start*.74f+Vector3.Up*.61f,end*.74f+Vector3.Up*.61f,Vector3.Up,ink,1.15f);
        }
        return b.Make(true);
    }

    public static ArrayMesh Hull(string paint)
    {
        var b=new ModelBuilder();
        foreach(int side in new[]{-1,1})
        {
            b.Block(0,.06f,side*.91f,3.86f,.83f,.54f,"262923",1.04f);
            b.Block(.02f,.84f,side*.91f,4.27f,.12f,.69f,paint);
            for(int i=0;i<6;i++)
            {
                float x=(i-2.5f)*.61f;
                b.Rod(new(x,.41f,side*1.13f),new(x,.41f,side*1.23f),.304f,"505344",11);
                b.Rod(new(x,.41f,side*1.22f),new(x,.41f,side*1.26f),.174f,"aaa787",7);
                b.Rod(new(x,.41f,side*1.25f),new(x,.41f,side*1.29f),.087f,"454638",6);
            }
            for(int i=0;i<19;i++)
            {
                float x=(i-9)*.211f;
                b.Block(x,.014f,side*.91f,.12f,.114f,.60f,"40423b");
                b.Block(x,.745f,side*.91f,.14f,.075f,.59f,"484a43");
            }
            b.Block(-1.29f,1.02f,side*1.07f,.89f,.29f,.36f,"6e6a4f",.94f);
            b.Block(-1.29f,1.11f,side*1.07f,.95f,.06f,.38f,"484130");
            b.Rod(new(1.47f,1.02f,side*.93f),new(1.79f,1.02f,side*.93f),.094f,"383c31");
            b.Rod(new(1.76f,1.02f,side*.93f),new(1.81f,1.02f,side*.93f),.084f,"ecd39c");
        }
        b.Block(0,.49f,0,4.13f,.81f,1.88f,paint,.82f);
        b.Block(-.15f,1.27f,0,3.39f,.19f,1.68f,paint,.92f);
        b.Block(1.36f,1.19f,-.42f,.26f,.182f,.44f,"262f2d");
        for(int i=0;i<6;i++)b.Block(-1.42f,1.46f,(i-2.5f)*.19f,.48f,.08f,.109f,"363931");
        b.Rod(new(-1.89f,.84f,.72f),new(-2.14f,1.24f,.72f),.1f,"373127");
        return b.Make();
    }

    public static ArrayMesh Turret(string paint,string trim)
    {
        var b=new ModelBuilder();
        b.Rod(default,new(0,.11f,0),1.01f,"3f453c",12);
        b.Rod(new(0,.09f,0),new(0,.78f,0),1.05f,paint,10,.74f);
        b.Rod(new(-.21f,.76f,.13f),new(-.21f,.93f,.13f),.365f,"39433c",10);
        b.Rod(new(-.21f,.93f,.13f),new(-.21f,1.01f,.13f),.383f,paint,10);
        b.Rod(new(.22f,.74f,-.38f),new(.22f,.85f,-.38f),.185f,"4a4d40",8);
        b.Block(.81f,.18f,0,.41f,.56f,.71f,"50584a");
        b.Block(-.95f,.18f,0,.51f,.46f,1.02f,paint,.93f);
        b.Rod(new(-.62f,.67f,-.35f),new(-.86f,2.02f,-.35f),.025f,"363632",5);
        for(int s=-1;s<=1;s+=2)
        {
            b.Block(-.05f,.29f,s*.926f,.44f,.24f,.064f,trim);
            b.Block(-.05f,.36f,s*.97f,.32f,.072f,.04f,"e2dbbc");
        }
        return b.Make();
    }
    public static ArrayMesh Barrel()
    {
        var b=new ModelBuilder();
        b.Rod(new(-.4f,0,0),new(.46f,0,0),.192f,"454b40",9,.91f);
        b.Rod(default,new(2.59f,0,0),.119f,"384137",8,.83f);
        b.Rod(new(2.36f,0,0),new(2.7f,0,0),.152f,"565c51",8);
        b.Rod(new(2.693f,0,0),new(2.72f,0,0),.090f,"151c19",8);
        return b.Make();
    }

    public static ArrayMesh Lorry(string paint)
    {
        var b=new ModelBuilder();
        b.Block(0,.48f,0,4.62f,.42f,1.58f,"33362e");
        b.Block(1.72f,.82f,0,1.21f,.52f,1.42f,paint,.92f);
        b.Block(.74f,.82f,0,1.17f,1.43f,1.76f,paint,.92f);
        b.Block(.78f,1.59f,0,1.16f,.48f,1.72f,"384b50",.95f);
        b.Block(.78f,2.08f,0,1.2f,.13f,1.83f,paint,.92f);
        b.Block(-1.06f,.79f,0,2.43f,.59f,1.84f,"514633");
        b.Block(-1.06f,1.34f,0,2.47f,.88f,1.88f,"928260",.94f);
        b.Block(-1.06f,2.19f,0,2.39f,.26f,1.77f,"938663",.71f);
        b.Block(2.323f,.79f,0,.089f,.46f,.78f,"30332c");
        for(int i=0;i<5;i++)b.Block(2.37f,.8f,(i-2)*.138f,.04f,.435f,.062f,"8b8977");
        foreach(int sign in new[]{-1,1})
        {
            b.Block(2.26f,1.08f,sign*.607f,.15f,.176f,.18f,"f8e4aa");
            b.Block(.63f,1.28f,sign*.89f,.24f,.057f,.061f,"bbb191");
            foreach(float x in new[]{-1.83f,-1.03f,1.63f})
            {
                b.Rod(new(x,.46f,sign*.74f),new(x,.46f,sign*1.01f),.433f,"2a2c28",12);
                b.Rod(new(x,.46f,sign*.98f),new(x,.46f,sign*1.06f),.239f,paint,9);
            }
        }
        return b.Make();
    }

    // The rig is built around the hip. Raised arms grip the stock and
    // fore-end. Head, pelvis, knees and feet can move independently.
    public static ArrayMesh Coat(string paint)
    {
        var b=new ModelBuilder();
        b.Block(0,-.105f,0,.45f,.39f,.61f,paint,.83f);
        b.Block(.02f,.241f,0,.36f,.63f,.54f,paint,1.11f);
        b.Block(.003f,.238f,0,.464f,.12f,.609f,"543f2e");
        b.Block(.26f,.25f,0,.056f,.1f,.095f,"bbab72");
        b.Block(-.308f,.272f,0,.26f,.58f,.54f,"706144",.94f);
        b.Rod(new(-.38f,.82f,-.315f),new(-.38f,.82f,.315f),.133f,"8e8261");
        foreach(int s in new[]{-1,1})
        {
            b.Block(.085f,.21f,s*.32f,.209f,.21f,.117f,"67533b");
            b.Rod(new(.221f,.35f,s*.093f),new(.191f,.865f,s*.239f),.031f,"4d4230",5);
            float reach=s==1?.392f:.721f;
            b.Rod(new(.012f,.762f,s*.28f),new(.129f,.415f,s*.378f),.132f,paint,7,.84f);
            b.Rod(new(.129f,.418f,s*.378f),new(reach,.641f,.124f),.113f,paint,7,.72f);
            b.Rod(new(reach,.641f,.14f),new(reach+.04f,.69f,.1f),.09f,"b88f70",7);
        }
        b.Rod(new(.123f,.642f,.264f),new(.96f,.738f,-.09f),.079f,"62422b",6,.87f);
        b.Rod(new(.79f,.744f,-.014f),new(1.54f,.813f,-.327f),.042f,"28312e",6);
        b.Block(.575f,.562f,.064f,.123f,.16f,.078f,"40392e");
        return b.Make();
    }
    public static ArrayMesh Helmet(string paint)
    {
        var b=new ModelBuilder();
        b.Rod(new(0,-.12f,0),new(.034f,.13f,0),.101f,"a67e62");
        b.Rod(new(.052f,.013f,0),new(.026f,.348f,0),.185f,"c39370",9,1.18f);
        b.Block(.231f,.119f,0,.065f,.085f,.08f,"c69571",.84f);
        b.Block(.224f,.194f,0,.026f,.037f,.211f,"614733");
        b.Rod(new(0,.243f,0),new(.012f,.294f,0),.302f,"3c4439",10,.96f);
        b.Rod(new(0,.289f,0),new(0,.431f,0),.266f,paint,10,.92f);
        b.Rod(new(0,.429f,0),new(0,.519f,0),.243f,paint,10,.47f);
        return b.Make();
    }
    public static ArrayMesh Thigh(string paint)
    {
        var b=new ModelBuilder();
        b.Rod(new(0,-.512f,0),default,.113f,paint,7,1.32f);
        b.Rod(new(0,-.567f,0),new(0,-.456f,0),.116f,paint,7);
        return b.Make();
    }
    public static ArrayMesh Shin(string paint)
    {
        var b=new ModelBuilder();
        b.Rod(new(0,-.239f,0),default,.119f,paint,7,.88f);
        b.Rod(new(0,-.523f,0),new(0,-.211f,0),.085f,"3f392c",8,1.38f);
        return b.Make();
    }
    public static ArrayMesh Boot()
    {
        var b=new ModelBuilder();
        b.Block(.082f,-.076f,0,.374f,.121f,.21f,"393126",.77f);
        b.Block(.082f,-.091f,0,.385f,.044f,.22f,"292721");
        return b.Make();
    }

    public static ArrayMesh Aircraft()
    {
        var b=new ModelBuilder();
        b.Rod(new(-2,.45f,0),new(.78f,.45f,0),.093f,"bdbdaf",9,3.1f);
        b.Rod(new(.76f,.45f,0),new(1.58f,.45f,0),.298f,"848671",9,.57f);
        b.Block(.077f,.479f,0,.94f,.12f,5.09f,"90947f",.71f);
        b.Block(-1.61f,.52f,0,.56f,.09f,1.71f,"686e5b",.76f);
        b.Block(-1.68f,.5f,0,.72f,.62f,.112f,"60664f",.53f);
        b.Block(.38f,.6f,0,.96f,.33f,.372f,"334950",.61f);
        b.Block(.31f,.726f,0,.06f,.211f,.314f,"b4b09a");
        for(int s=-1;s<=1;s+=2)
        {
            b.Rod(new(-.45f,.46f,s*.98f),new(.96f,.49f,s*.98f),.181f,"565f58",8,1.16f);
            b.Rod(new(.068f,.554f,s*1.636f),new(.068f,.602f,s*1.636f),.255f,"e6ddbe",12);
            b.Rod(new(.068f,.601f,s*1.636f),new(.068f,.628f,s*1.636f),.129f,"8b4337",12);
        }
        b.Rod(new(1.55f,.45f,0),new(1.72f,.45f,0),.197f,"ac7e46",8,.25f);
        return b.Make();
    }
    public static ArrayMesh Propeller()
    {
        var b=new ModelBuilder();
        for(int k=0;k<3;k++)
        {
            var p=Vector3.Up.Rotated(Vector3.Right,k*Mathf.Tau/3);
            b.Rod(default,p*.67f,.066f,"343936",5,.42f);
            b.Rod(p*.607f,p*.685f,.041f,"ddbf68",5);
        }
        return b.Make();
    }
    public static ArrayMesh Piece(Vector3 start,Vector3 end,float radius,string paint)
    {
        var b=new ModelBuilder();
        b.Rod(start,end,radius,paint,6);
        return b.Make();
    }
    public static ArrayMesh Silk(string color)
    {
        var b=new ModelBuilder();
        b.Block(.112f,-.66f,0,.235f,.66f,.026f,color);
        b.Block(.112f,-.634f,0,.236f,.053f,.036f,"e4c481");
        b.Block(.112f,-.075f,0,.236f,.053f,.036f,"dddac5");
        return b.Make();
    }
}
