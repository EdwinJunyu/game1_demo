using System;
using System.Linq;

namespace Overlap.Core;

public sealed partial class Run
{
    public static readonly string[] Stages=["轻度","中度","高度","临界","完全重叠"];
    public int Stage
    {
        get
        {
            int s=Tick/Hz;
            if(Overlap) return 4;
            if(Plan.Name=="T03") return s>=660?3:s>=480?2:s>=240?1:0;
            return s>=Plan.Collapse*3/4?3:s>=Plan.Collapse/2?2:s>=Plan.Collapse/4?1:0;
        }
    }
    public string Eligibility=>Locked!=null?"已锁定，继续坚守":Stranded?"通道全闭，无法撤离":"仍有通道";
    public int ChannelState=>(Locked==null?0:Locked==Gates[0]?16:32)
        +(Gates[0].Known?1:0)+(Gates[1].Known?2:0)+(Gates[0].Closed?4:0)+(Gates[1].Closed?8:0);
    public string Bulletin()
    {
        if(Stranded || Locked!=null) return Eligibility;
        string Remaining(Gate g)
        {
            int left=(g.Deadline-Tick+Hz-1)/Hz;
            string time=(left>=60?$"{left/60}分":"")+(left%60>0?$"{left%60}秒":"");
            return $"{g.Name} 剩 {time}";
        }
        var times=Gates.Where(g=>g.Known && !g.Closed).Select(Remaining);
        return string.Join("，",times.Prepend(Eligibility));
    }
}
