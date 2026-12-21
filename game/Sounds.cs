using System;
using Godot;
namespace Overlap;

// 原创合成音效。启动时生成一次，重用声部，命中与提示声分开。
public partial class Sounds : Node
{
    private readonly AudioStreamPlayer[] _channels = new AudioStreamPlayer[10];
    public override void _Ready()
    {
        double[] notes=[510,660,1180,125,420,99,780,350,245,990];
        double[] lengths=[.06,.48,.12,.36,.085,.22,.36,.45,.16,.35];
        var random=new Random(1729);
        for(int id=0;id<notes.Length;id++)
        {
            var data=new byte[2*(int)(22050*lengths[id])];
            double phase=0;
            for(int i=0;i<data.Length/2;i++)
            {
                double t=2.0*i/data.Length;
                double pitch=id switch { 1 or 6 or 9=> t<.42?1:1.5, 2=>1+t, 7=>1+.12*Math.Sin(35*t), _=>1-.65*t };
                phase+=Math.Tau*notes[id]*pitch/22050;
                double wave=Math.Sin(phase)+.25*Math.Sin(2*phase);
                if(id is 0 or 3 or 5 or 8) wave+=random.NextDouble()-.5;
                short v=(short)(wave*12000*Math.Pow(1-t,2)*Math.Min(t*50,1));
                data[i*2]=(byte)v;
                data[i*2+1]=(byte)(v>>8);
            }
            var clip=new AudioStreamWav {Format=AudioStreamWav.FormatEnum.Format16Bits,MixRate=22050,Data=data};
            var player=new AudioStreamPlayer {Stream=clip,VolumeDb=id==0?-23:-10};
            _channels[id]=player;
            AddChild(player);
        }
    }
    public void Cue(int id) => _channels[id].Play();
}
