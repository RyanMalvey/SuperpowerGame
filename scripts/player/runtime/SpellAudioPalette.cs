using System;
using Godot;
namespace SuperpowerGame.Player;
/// <summary>Cached original synthesized placeholder sound palette. Swap these streams for
/// recorded assets later without touching cast authority or simulation.</summary>
public static class SpellAudioPalette
{
    private static AudioStreamWav? _cast,_impact;
    private static int _users;
    public static AudioStreamWav Cast=>_cast ??=Make(false);
    public static AudioStreamWav Impact=>_impact ??=Make(true);
    internal static void Acquire()=>_users++;
    internal static void Release()
    {
        if(--_users>0) return;
        _cast?.Dispose(); _impact?.Dispose(); _cast=null; _impact=null;
    }
    private static AudioStreamWav Make(bool impact)
    {
        int rate=SpellPresentationTuning.AudioSampleRate,count=(int)(rate*(impact ? 0.28:0.38));
        var pcm=new byte[count*2]; var random=new Random(impact ? 81:42); float low=0,phase=0;
        for(int i=0;i<count;i++)
        {
            float t=i/(float)count;
            low=low*0.8f+((float)random.NextDouble()*2-1)*0.2f;
            float envelope=Mathf.Min(t*40,1)*Mathf.Exp(-t*(impact ? 7:4));
            phase+=Mathf.Tau*(impact ? 110-70*t:150+350*t)/rate;
            float sample=(low*(impact ? 1.2f:0.7f)+Mathf.Sin(phase)*(impact ? 0.45f:0.15f))*envelope;
            short value=(short)(Mathf.Clamp(sample,-1,1)*short.MaxValue);
            pcm[i*2]=(byte)(value&255); pcm[i*2+1]=(byte)((value>>8)&255);
        }
        return new AudioStreamWav { Format=AudioStreamWav.FormatEnum.Format16Bits,MixRate=rate,Data=pcm };
    }
}
