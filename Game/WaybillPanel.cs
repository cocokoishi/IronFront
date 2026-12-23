using Godot;
using IronFront.Core;
using static IronFront.Core.Catalog;

namespace IronFront.Game;

public partial class IronFront
{
    private (GameState? State,int Day,int Revision,int Contracts,string Side,string Goods) _sellerKey;
    private Simulation.Seller[] _sellers=[];
    private (GameState? State,int Day,int Revision,int Contracts,Relation? Existing,string From,string To,string Goods,double Amount) _quoteKey;
    private Waybill? _forecastBill,_mappedBill;
    private bool _futureFreight;
    private Vector2[] _cargoPath=[];
    private int[] _cargoStops=[];
    private int _seaEnd;
    private bool WaybillOpen=>_screen==Screen.Campaign && _panel=="industry" && !_atlasOnly && _tab==7;
    private Simulation.Seller[] Sources(Country c)
    {
        var key=(S,S.Day,S.Revision,S.Agreements.Count,c.Tag,_goods);
        if(key!=_sellerKey)
        {
            _sellerKey=key;_sellers=Game.Suppliers(c,_goods).ToArray();
        }
        return _sellers;
    }
    private Waybill? Quote(Relation r,bool existing=true)
    {
        var key=(S,S.Day,S.Revision,S.Agreements.Count,existing?r:null,r.A,r.B,r.Goods,r.Amount);
        if(key!=_quoteKey)
        {
            _forecastBill=Game.QuoteFreight(r);
            _quoteKey=key;
        }
        return _forecastBill;
    }
    private void OpenWaybill(Relation deal)
    {
        _agreement=deal;_futureFreight=deal.Freight==null;_tab=7;
        _mappedBill=null;
        SetCargoChart(_futureFreight?Quote(deal):deal.Freight,true);
        RequestRedraw();
    }
    private void FrameCargo(int site)
    {
        if(site<=0)return;
        _flight=null;_map.Selected=site;
        _map.Focus(site,Math.Clamp(_map.Zoom,2.3f,5.2f),new(907,446));RequestRedraw();
    }
    private void SetCargoChart(Waybill? bill,bool frame)
    {
        if(_mappedBill!=bill)
        {
            _mappedBill=bill;_cargoPath=[];_cargoStops=[];_seaEnd=0;
            if(bill==null || bill.Stations.Length==0)return;
            static Vector2 PlaceAt(int id)=>new(Map[id].X,Map[id].Y);
            var points=new List<Vector2>();
            if(bill.Origin>0)points.Add(PlaceAt(bill.Origin));
            if(bill.Waters.Length>0)
            {
                var sail=new SeaCourse(bill.Stations[0],bill.Stations[1],bill.Waters);
                points.Add(PlaceAt(bill.Stations[0]));
                foreach(var p in sail.Points)points.Add(new((float)p.X,(float)p.Y));
                points.Add(PlaceAt(bill.Stations[1]));
                _seaEnd=points.Count-1;
            }
            else if(bill.RelayTrack.Length==0)foreach(int id in bill.Stations)points.Add(PlaceAt(id));
            foreach(int site in bill.RelayTrack)points.Add(PlaceAt(site));
            if(bill.Destination>0)points.Add(PlaceAt(bill.Destination));
            _cargoPath=[..points];
            _cargoStops=bill.Stations.Concat(bill.RelayStops).Prepend(bill.Origin).Append(bill.Destination).Where(id=>id>0).Distinct().ToArray();
        }
        if(!frame || _cargoPath.Length<2)return;
        _flight=null;_map.Selected=bill is {At:>0}?bill.At:-1;
        var low=_cargoPath.Aggregate((a,b)=>a.Min(b));var high=_cargoPath.Aggregate((a,b)=>a.Max(b));
        float span=Math.Max(high.X-low.X,(high.Y-low.Y)*1.36f);
        _map.FramePoint(low.Lerp(high,.5f),new(905,463),Math.Clamp(755/Math.Max(1,span),.21f,4.6f),64,0);
    }
    private void TraceFreight(float time)
    {
        if(_mappedBill==null || _cargoPath.Length<2 || _agreement==null || !S.Agreements.Contains(_agreement))return;
        var bill=_mappedBill;
        Color ink=bill.Loaded<=.001?Red:bill.Waters.Length>0?new Color("90d4ed"):Gold;
        float start=(time*36)%65;
        for(int i=1;i<_cargoPath.Length;i++)
        {
            var a=_cargoPath[i-1];var b=_cargoPath[i];
            if(Math.Abs(a.X-b.X)>Width*.5f)continue;
            var first=_map.Project(a.X,a.Y,0);var last=_map.Project(b.X,b.Y,0);
            float length=first.DistanceTo(last);
            if(!float.IsFinite(length) || length<.01f || length>9000)continue;
            var limits=VisibleMap.Grow(50);
            if(limits.HasPoint(first) || limits.HasPoint(last) || limits.Intersects(new Rect2(first,last-first).Abs()))
            {
                _pen.DrawLine(first,last,Op(Black,.8f),6.0f,true);
                if(i<=_seaEnd)_pen.DrawLine(first,last,ink,2.7f,true);
                else _pen.DrawDashedLine(first,last,bill.Loaded<=.001?Red:Gold,2.9f,7,true,true);
                if(bill.Loaded>0)
                for(float d=start;d<length;d+=65)
                {
                    var pos=first.Lerp(last,d/length);var direction=(last-first)/length;
                    var tail=pos-direction*8;
                    _pen.DrawLine(tail+direction.Orthogonal()*4,pos,White,2.3f,true);
                    _pen.DrawLine(tail-direction.Orthogonal()*4,pos,White,2.3f,true);
                }
            }
            start=Mathf.PosMod(start-length,65);
        }
        for(int i=0;i<_cargoStops.Length;i++)
        {
            var id=_cargoStops[i];var dot=_map.Project(id);
            if(!VisibleMap.HasPoint(dot))continue;
            bool terminal=i==0 || i==_cargoStops.Length-1;
            Color hue=id==bill.At?Red:i==0?Green:terminal?Gold:ink;
            float size=id==bill.At?10:terminal?8:5;
            Dot(dot.X,dot.Y,size+2,Ink);Dot(dot.X,dot.Y,size,hue);
            if(id==bill.At)Ring(dot.X,dot.Y,15+2*Mathf.Sin(time*3),Red,2);
            if(terminal && dot.X>466 && dot.X<1478 && dot.Y>147 && dot.Y<800)
            {
                float width=Math.Clamp(Map[id].Name.Length*17+31,82,167);
                var x=Math.Clamp(dot.X-width*.5f,470,1482-width);var y=dot.Y+(i==0?-49:17);
                Bevel(x,y,width,31,Op(Ink,.95f),hue);CenterText(x,y+3,width,Map[id].Name,16,hue,_bold);
            }
        }
    }

    private void WaybillPanel(Country c)
    {
        Button(Left,180,127,38,"返回合同",()=>_tab=2,glyph:"prev",size:16);
        if(_agreement is not {} r || !S.Agreements.Contains(r))
        {
            _mappedBill=null;
            Para(Left,288,Pane,"当前没有可查的货单，请从合同列表选择一项贸易或援助。",18,Bone,3);
            return;
        }
        bool trade=r.Kind=="trade";
        var from=Game.C(trade?r.B:r.A);var to=Game.C(trade?r.A:r.B);
        var next=Quote(r);
        var bill=_futureFreight?next:r.Freight;
        SetCargoChart(bill,false);
        Button(168,180,130,38,"已结算",r.Freight==null?null:()=>{_futureFreight=false;SetCargoChart(r.Freight,true);},active:!_futureFreight,size:16);
        Button(306,180,137,38,"预计下次",next==null?null:()=>{_futureFreight=true;SetCargoChart(next,true);},active:_futureFreight,size:16);
        Bevel(Left,232,Pane,88,Inset,Black);
        Flag(from.Tag,47,244,56,35);Flag(to.Tag,373,244,56,35);
        LabelAt(46,284,from.Name,15,Paper,127,_bold);Right(429,284,to.Name,15,Paper,_bold,127);
        CenterText(109,242,258,(trade?"进口":"援助")+"  ·  "+Simulation.Goods(r.Goods),18,Gold,_bold);
        CenterText(159,277,158,$"每日 {r.Amount:0.##}   ›",16,Bone,_bold);
        if(bill==null)
        {
            Para(Left,370,Pane,"当前无法履约，请核对条约有效期、禁运和交战关系。",16,Gold,3);
            return;
        }
        Section(Left,339,Pane,(_futureFreight?"预计发运  ":"实际发运  ")+Format(bill.Day),bill.Route+$"   {bill.Km:N0} km");
        string[] stages=["约定","装载","途中损失","签收"];
        double[] units=[r.Amount,bill.Loaded,bill.Loaded-bill.Received,bill.Received];
        for(int i=0;i<4;i++)
        {
            float x=Left+i*104;
            Color tint=i==2?units[i]>.001?Red:Muted:i==3?Green:Paper;
            Bevel(x,380,98,76,Gun,Line);
            CenterText(x,386,98,stages[i],15,Muted);
            CenterText(x,411,98,units[i].ToString("0.##"),18,tint,_mono);
            Meter(x+9,443,80,5,units[i]/Math.Max(.001,r.Amount),tint);
        }
        LabelAt(Left+2,469,bill.Status,16,bill.Constraint==""?Green:Red,270,_bold);
        Right(End-1,469,trade?$"货款 {bill.Payment:N3}":"援助免付",15,Bone,_bold,133);
        Section(Left,511,Pane,bill.RelayName!=""?bill.RelayName:bill.Waters.Length==0?"铁路过境站":"装卸港与沿途海区","ROUTE");
        string itinerary=bill.Itinerary();
        Para(Left+2,549,Pane-4,itinerary,16,Bone,3);
        HitArea(Rect(Left,544,Pane,79),"过境线路",null,itinerary+"\n铁路虚线指示口岸之间的运输方向。海上航程计入往返与装卸工时。");
        if(bill.Stations.Length>0)
        {
            int first=bill.Stations[0];int last=bill.RelayStops.LastOrDefault(bill.Stations[^1]);
            if(bill.Waters.Length!=0 && bill.RelayStops.Length!=0)
            {
                int transfer=bill.RelayStops[0];
                Button(Left,632,132,42,Map[first].Name,()=>FrameCargo(first),"放大始发口岸",glyph:"target",size:15);
                Button(Left+138,632,132,42,Map[transfer].Name,()=>FrameCargo(transfer),"查看海陆中转站",glyph:"target",size:15);
                Button(Left+276,632,132,42,Map[last].Name,()=>FrameCargo(last),"放大到达口岸",glyph:"target",size:15);
            }
            else
            {
                Button(Left,632,202,42,Map[first].Name,()=>FrameCargo(first),"放大始发口岸",glyph:"target",size:15);
                Button(241,632,202,42,Map[last].Name,()=>FrameCargo(last),"放大到达口岸",glyph:"target",size:15);
            }
        }
        double military=Game.MilitaryConvoys(c);
        if(bill.Waters.Length>0)
        {
            KeyValue(697,"双方船只占用",$"{bill.ExporterHulls:0.0} + {bill.ImporterHulls:0.0} 艘");
            KeyValue(731,"我方军需 / 贸易船池",$"{military:0.0} / {Math.Max(0,c.Convoys-military):0.0} 艘");
            HitArea(Rect(Left,692,Pane,73),"运输船分配",null,$"本单合计 {bill.Hulls:N1} 艘，发运方与收货方共担。\n我方另有 {Simulation.CommittedHulls(c):N1} 艘正在运兵。\n所有贸易和援助订单共用剩余船只。");
        }
        else
        {
            string note=bill.Route=="中断"?"检查交战国、港口以及海峡是否仍能通行。":
                bill.Constraint=="铁路拥堵"?$"口岸运力不足。未发出 {r.Amount-bill.Loaded:0.##} 单位，仍留在出口仓库。":
                "本单占用铁路通过能力。过境国封锁线路时，运输可能受阻。";
            Para(Left+2,699,Pane-5,note,16,Bone,3);
        }
        Button(Left,799,200,51,"重新定位全程",bill.Stations.Length==0?null:()=>{SetCargoChart(bill,true);RequestRedraw();},glyph:"world");
        if(bill.At>0)Button(241,799,202,51,"查看瓶颈",()=>FrameCargo(bill.At),active:true,glyph:"target");
        else Button(241,799,202,51,trade?"其他供应方":"查看库存",()=>{_source="";_page=0;_goods=r.Goods;_tab=trade?1:3;},glyph:"trade");
    }
}
