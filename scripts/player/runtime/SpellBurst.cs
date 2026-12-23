using Godot;
namespace SuperpowerGame.Player;
/// <summary>Short-lived bounded cosmetic particles/light/spatial sound; owns no colliders.</summary>
public partial class SpellBurst : Node3D
{
    public Color Tint { get; set; }=new(0.7f,0.85f,1);
    public bool Impact { get; set; }
    private float _remaining=SpellPresentationTuning.BurstSeconds;
    private OmniLight3D _light=null!;
    private AudioStreamPlayer3D? _sound;
    public override void _Ready()
    {
        var material=new StandardMaterial3D { AlbedoColor=Tint,EmissionEnabled=true,Emission=Tint,EmissionEnergyMultiplier=1.5f };
        AddChild(new CpuParticles3D { Amount=SpellPresentationTuning.BurstParticles,OneShot=true,Explosiveness=1,
            Lifetime=SpellPresentationTuning.BurstSeconds*0.7f,Direction=Vector3.Up,Spread=160,
            InitialVelocityMin=Impact ? 1:0.5f,InitialVelocityMax=Impact ? 4:2.5f,Gravity=Vector3.Down*3,
            ScaleAmountMin=0.018f,ScaleAmountMax=0.065f,
            Mesh=new BoxMesh { Size=Vector3.One,Material=material },Emitting=true });
        _light=new OmniLight3D { LightColor=Tint,LightEnergy=1.4f,OmniRange=3,ShadowEnabled=false }; AddChild(_light);
        // Headless verification has no listener/output and runs faster than the audio clock.
        if(DisplayServer.GetName()=="headless") return;
        _sound=new AudioStreamPlayer3D { Stream=Impact ? SpellAudioPalette.Impact:SpellAudioPalette.Cast,
            VolumeDb=Impact ? SpellPresentationTuning.ImpactVolumeDb:SpellPresentationTuning.CastVolumeDb,
            MaxDistance=SpellPresentationTuning.HearingDistance,UnitSize=4 };
        AddChild(_sound); _sound.Play();
    }
    public override void _Process(double delta)
    { _remaining-=(float)delta; _light.LightEnergy=Mathf.Max(0,_remaining/SpellPresentationTuning.BurstSeconds); if(_remaining<=0) QueueFree(); }
    public override void _ExitTree() { if(_sound is not null) { _sound.Stop(); _sound.Stream=null; } }
}
