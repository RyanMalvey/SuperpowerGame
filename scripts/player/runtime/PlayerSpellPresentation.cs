using System.Collections.Generic;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Player;
/// <summary>Local cosmetic observer. Successful authoritative casts drive visuals/audio;
/// resolved ability/character contacts drive feedback. Terrain-only velocity discontinuities remain a cosmetic fallback.</summary>
public partial class PlayerSpellPresentation : Node3D
{
    private AbilitySimulationWorld _world=null!;
    public string LastImpact { get; private set; }="";
    private float _impactTextTime;
    private PlayerSpellCaster _caster=null!;
    private readonly List<(AbilityBody Body,Vector3 Velocity,float Cooldown)> _tracked=new();
    private readonly List<SpellBurst> _bursts=new();
    private readonly List<ImpulsePulse> _pulses=new();
    private readonly List<(Vector3 Position,Color Tint)> _impacts=new();
    public int ActiveBursts=>_bursts.Count(b=>IsInstanceValid(b) && !b.IsQueuedForDeletion());
    public void Initialize(PlayerSpellCaster caster,AbilitySimulationWorld world) { _world=world; world.ImpactResolved+=OnImpact; _caster=caster; SpellAudioPalette.Acquire(); caster.CastSucceeded+=OnCast; }
    private void OnCast(SpellCastInstance cast)
    {
        if(cast.ImpulseResult is {} pulse) {
            Burst(pulse.Origin,MaterialPreset.For(cast.Definition!.Material).Color,false);
            _pulses.RemoveAll(p=>!IsInstanceValid(p) || p.IsQueuedForDeletion());
            if(_pulses.Count<SpellPresentationTuning.MaximumBursts) { var view=new ImpulsePulse { Result=pulse,TopLevel=true }; AddChild(view); _pulses.Add(view); }
        }
        foreach(var body in cast.Members.Take(4))
        {
            var color=MaterialPreset.For(cast.Definition!.Material).Color;
            Burst(body.GlobalPosition,color,false);
            var mesh=body.GetNode<MeshInstance3D>("Mesh");
            // Preserve specialized surface shaders (for example persistent breach cutouts).
            if(mesh.MaterialOverride is not ShaderMaterial)
            {
                var material=new ShaderMaterial { Shader=GD.Load<Shader>("res://shaders/ability_surface.gdshader") };
                material.SetShaderParameter("base_color",color); mesh.MaterialOverride=material;
            }
            if(body.Phase!=MatterPhase.Liquid && !body.IsAnchored)
            {
                body.AddChild(new CpuParticles3D { Name="FlightMotes",Amount=SpellPresentationTuning.TrailParticles,
                    Lifetime=SpellPresentationTuning.TrailSeconds,LocalCoords=false,Emitting=true,
                    InitialVelocityMin=0,InitialVelocityMax=0.2f,Gravity=Vector3.Zero,
                    ScaleAmountMin=0.008f,ScaleAmountMax=0.025f,
                    Mesh=new BoxMesh { Size=Vector3.One,Material=new StandardMaterial3D { AlbedoColor=color,EmissionEnabled=true,Emission=color } } });
            }
            if(_tracked.Count>=SpellPresentationTuning.MaximumTrackedBodies)
            _tracked.RemoveAt(0);
            _tracked.Add((body,body.LinearVelocity,0));
        }
    }
    private void Burst(Vector3 position,Color color,bool impact)
    {
        _bursts.RemoveAll(b=>!IsInstanceValid(b) || b.IsQueuedForDeletion());
        if(_bursts.Count>=SpellPresentationTuning.MaximumBursts) return;
        var burst=new SpellBurst { Tint=color.Lightened(0.2f),Impact=impact,TopLevel=true };
        AddChild(burst); burst.GlobalPosition=position; _bursts.Add(burst);
    }
    public override void _PhysicsProcess(double delta)
    {
        _impactTextTime-=(float)delta; if(_impactTextTime<=0) LastImpact="";
        foreach(var impact in _impacts) Burst(impact.Position,impact.Tint,true);
        _impacts.Clear();
        for(int i=_tracked.Count-1;i>=0;i--)
        {
            var (body,previous,cooldown)=_tracked[i];
            if(!IsInstanceValid(body) || !body.IsAlive) { _tracked.RemoveAt(i); continue; }
            cooldown-=(float)delta; var velocity=body.LinearVelocity;
            if(cooldown<=0 && previous.Length()>SpellPresentationTuning.ImpactSpeedChange && previous.DistanceTo(velocity)>SpellPresentationTuning.ImpactSpeedChange)
            { Burst(body.GlobalPosition,new(0.65f,0.8f,0.9f),true); cooldown=SpellPresentationTuning.ImpactCooldown; }
            _tracked[i]=(body,velocity,cooldown);
        }
    }
    private void OnImpact(ImpactFeedback impact)
    {
        if(!_world.Casts.Any(c=>ReferenceEquals(c.Caster,_caster.Source) && (c.Id==impact.CastA || c.Id==impact.CastB))) return;
        LastImpact=impact.Outcome==ContactMode.CharacterHit ? $"Hit: {impact.DamageB:F0} damage":impact.Outcome switch { ContactMode.PunchThrough=>"Punched through",ContactMode.Chipped=>"Chipped surface",ContactMode.Embedded=>"Embedded",ContactMode.Bounce=>"Deflected",ContactMode.PassedOpening=>"Passed through opening",ContactMode.BothShattered=>"Both shattered",_=>"Object broken" }; _impactTextTime=SpellPresentationTuning.ImpactTextSeconds;
        // A resolved contact suppresses the terrain fallback for these cast members.
        for(int i=0;i<_tracked.Count;i++)
        {
            var item=_tracked[i]; if(IsInstanceValid(item.Body) && (item.Body.CastId==impact.CastA || item.Body.CastId==impact.CastB))
                _tracked[i]=(item.Body,item.Body.LinearVelocity,SpellPresentationTuning.ImpactCooldown);
        }
        if(impact.Outcome==ContactMode.PassedOpening || _impacts.Count>=SpellPresentationTuning.MaximumBursts) return;
        Color tint=impact.Outcome switch { ContactMode.PunchThrough=>new(0.2f,1,0.65f),ContactMode.Chipped=>new(0.95f,0.65f,0.25f),ContactMode.Embedded=>new(1,0.85f,0.25f),ContactMode.CharacterHit=>new(1,0.35f,0.25f),_=>new(0.65f,0.8f,0.9f) };
        _impacts.Add((impact.Position,tint));
    }
    public override void _ExitTree()
    {
        if(_caster is not null) { _caster.CastSucceeded-=OnCast; SpellAudioPalette.Release(); }
        if(_world is not null) _world.ImpactResolved-=OnImpact;
    }
}
