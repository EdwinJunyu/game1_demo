using System;
using Godot;
using Overlap.Core;
namespace Overlap;

// 原创合成音效。启动时生成一次，重用声部，命中与提示声分开。
public partial class Sounds : Node
{
    private readonly AudioStreamPlayer[] _channels = new AudioStreamPlayer[10];
    public override void _Ready()
    {
        InitStation();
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
    private AudioStreamPlayer _street=null!,_pa=null!;
    private readonly AudioStreamWav[] _chimes=new AudioStreamWav[5];
    private string _voice="";
    private int _stage=-1,_state=-1,_next,_until;
    public string Caption {get;private set;}="";
    public bool HasVoice=>_voice.Length>0;
    public void Cue(int id)
    {
        if(id is 0 or 2 && (_pa.Playing || Caption!="")) return;
        _channels[id].Play();
    }
    private static AudioStreamWav Render(double duration,Func<double,double> sample,bool loop=false)
    {
        const int rate=22050;
        int count=(int)(duration*rate);
        byte[] pcm=new byte[count*2];
        for(int i=0;i<count;i++)
        {
            short value=(short)(Math.Clamp(sample(i/(double)rate),-1,1)*30000);
            pcm[2*i]=(byte)value;pcm[2*i+1]=(byte)(value>>8);
        }
        var wav=new AudioStreamWav {Format=AudioStreamWav.FormatEnum.Format16Bits,MixRate=rate,Data=pcm};
        if(loop) { wav.LoopMode=AudioStreamWav.LoopModeEnum.Forward;wav.LoopEnd=count; }
        return wav;
    }
    private void InitStation()
    {
        var voices=DisplayServer.TtsGetVoicesForLanguage("zh");
        if(voices.Length>0) _voice=voices[0];
        // 录像模式在入树前释放声音节点，待入树后再创建受其管理的播放器。
        _street=new();_pa=new();
        AddChild(_street);AddChild(_pa);
        _street.VolumeDb=-22;_pa.VolumeDb=-6;
        var rng=new Random(504);
        static double Tone(double t,double f)=>Math.Sin(Math.Tau*f*t);
        static double Bell(double t,double f)=>t<0?0:Math.Min(t*90,1)*Math.Exp(-4*t)*
            (.64*Tone(t,f)+.19*Tone(t,f*2.03)+.08*Tone(t,f*3.92));
        // 商店街的低频轨道声、驶过的车轮和门铃，循环首尾淡出。
        _street.Stream=Render(12,t=>{
            double pass=Math.Exp(-Math.Pow((t-6)/2,2));
            return Math.Min(1,Math.Min(t,12-t)*3)*(.07*Tone(t,58)+.03*Tone(t,87)+
                pass*(.17*Tone(t,82)+.15*(rng.NextDouble()-.5)+Bell(t%.41,165)*.22)+
                .35*(Bell(t-1,988)+Bell(t-1.25,784)+Bell(t-9,659)));
        },true);
        for(int i=0;i<5;i++)
        {
            _chimes[i]=Render(2.6,t=>{
                double pair=Bell(t,784)+Bell(t-.37,1046);
                return i switch {
                    0=>pair,
                    1=>pair+(t<1.6 && t%.32<.12?.32*(rng.NextDouble()-.5):0),
                    2=>pair+.7*Bell(t-.58,748)+.68*Bell(t-.94,993),
                    3=>Bell(t,990)+Bell(t-.18,990)+Bell(t-.36,990),
                    _=>.58*Tone(t,730-102*t)*Math.Sin(Math.PI*t/2.6)
                };
            });
        }
    }

    // 只在独立回归目录导出实际合成的波形，不录制用户设备。
    internal void ExportSamples(string directory)
    {
        for(int i=0;i<_chimes.Length;i++)
            _chimes[i].SaveToWav(System.IO.Path.Combine(directory,$"stage{i}.wav"));
        ((AudioStreamWav)_street.Stream).SaveToWav(System.IO.Path.Combine(directory,"street.wav"));
    }

    public void Ambient(bool enabled)
    {
        if(enabled==_street.Playing) return;
        if(enabled) _street.Play();else _street.Stop();
    }
    public void Silence()
    {
        _pa.Stop();
        if(HasVoice) DisplayServer.TtsStop();
        _stage=_state=-1;
        Caption="";
    }

    public void UpdateBroadcast(Run r,bool muted)
    {
        bool change=_stage!=r.Stage,gate=_state!=r.ChannelState;
        if(r.Tick>=_until) Caption="";
        bool urgent=false;
        foreach(var g in r.Gates)
            if(!g.Closed && g.Known && r.Locked==null && g.Deadline-r.Tick is 600 or 1800) urgent=true;
        if(!change && !gate && !urgent && r.Tick<_next) return;
        _stage=r.Stage;_state=r.ChannelState;
        _next=r.Tick+60*Run.Hz;
        _until=r.Tick+5*Run.Hz;
        Caption=r.Bulletin();
        if(muted) return;
        if(change || !gate && !urgent)
        {
            _pa.Stream=_chimes[_stage];
            _pa.Play();
        }
        // 一条新出口消息替换旧队列。灾变和通道资格分别计算，超时坚守不会误报全闭。
        if(HasVoice)
        {
            string intro=change && r.Overlap?"东京站，完全重叠。":"";
            DisplayServer.TtsSpeak(intro+Caption,_voice,88,r.Overlap?.78f:1f,1.13f,0,true);
        }
    }
}
