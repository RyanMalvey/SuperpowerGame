using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Sandbox;
/// <summary>Authoring bindings for one connected solid form emitted while cast is held.</summary>
public partial class ThreadForge
{
    private bool IsEmitter=>Document.Definition.Execution==SpellExecution.Emitter;
    private VBoxContainer _emitterChoices=null!;
    private Label _emitterHeadline=null!,_emitterHelp=null!;
    private SpinBox _emitterRate=null!,_emitterDuration=null!,_emitterShots=null!,_emitterLifetime=null!;
    private void BuildEmitterControls(VBoxContainer parent)
    {
        _emitterChoices=new VBoxContainer(); parent.AddChild(_emitterChoices);
        SpinBox Number(string text,float min,float max,float step)
        { _emitterChoices.AddChild(new Label { Text=text }); var n=new SpinBox { MinValue=min,MaxValue=max,Step=step }; _emitterChoices.AddChild(n); n.ValueChanged+=_=>ChangeEmitter(); return n; }
        _emitterHeadline=new Label { Text="Hold cast / projectile emitter",AutowrapMode=TextServer.AutowrapMode.WordSmart }; _emitterChoices.AddChild(_emitterHeadline);
        _emitterRate=Number("Shots per second",EmitterRules.MinimumRate,EmitterRules.MaximumRate,0.5f);
        _emitterDuration=Number("Maximum channel time / seconds",EmitterRules.MinimumSeconds,EmitterRules.MaximumSeconds,0.1f);
        _emitterShots=Number("Maximum shots per channel",EmitterRules.MinimumShots,EmitterRules.MaximumShots,1);
        _emitterLifetime=Number("Each projectile's lifetime / seconds",EmitterRules.MinimumProjectileLifetime,EmitterRules.MaximumProjectileLifetime,0.25f);
        _emitterHelp=new Label { AutowrapMode=TextServer.AutowrapMode.WordSmart }; _emitterChoices.AddChild(_emitterHelp);
    }
    public void ChooseEmitter(SpellEmitter? options=null)
    {
        var d=Document.Definition; var previous=Catalog.Setup;
        Document.Replace(SpellEmitterModel.Configure(d,options ?? d.Emitter));
        Catalog.SetSetup(new() { Placement=SpellPlacementMode.Projectile,Anchored=false,Trajectory=SpellTrajectoryChoice.Arc,
            LaunchSpeed=d.Execution!=SpellExecution.Impulse && previous.Placement==SpellPlacementMode.Projectile ? previous.LaunchSpeed:null });
        LoadDocument(); Say("Make one connected form, enter launch speed, then hold cast in the test room.");
    }
    private void ChangeEmitter()
    {
        if(_sync || !IsEmitter) return;
        Document.Replace(Document.Definition with { Emitter=new() { ShotsPerSecond=(float)_emitterRate.Value,
            MaximumSeconds=(float)_emitterDuration.Value,MaximumShots=(int)_emitterShots.Value,ProjectileLifetime=(float)_emitterLifetime.Value } });
        UpdateQuote();
    }
    private void LoadEmitterControls()
    {
        _sync=true; var e=Document.Definition.Emitter ?? new(); _emitterChoices.Visible=IsEmitter;
        bool water=IsEmitter && WaterEmissionModel.IsWater(Document.Definition);
        _emitterHeadline.Text=water ? "Hold cast / cohesive water stream":"Hold cast / projectile emitter";
        _emitterHelp.Text=water ? "One flow unit is your form's volume. Hold cast to feed one water cluster; release or Q stops. One focus per cohesive group. Samples expire naturally; no charge or activation yet.":"Hold left click to fire; release or Q stops. One focus while held. Paid shots keep flying. No charge or activation yet.";
        Label Caption(SpinBox n)=>n.GetParent().GetChild<Label>(n.GetIndex()-1);
        Caption(_emitterRate).Text=water ? "Flow units per second":"Shots per second";
        Caption(_emitterShots).Text=water ? "Maximum flow units":"Maximum shots per channel";
        Caption(_emitterLifetime).Text=water ? "Water sample lifetime / seconds":"Each projectile's lifetime / seconds";
        _emitterLifetime.MaxValue=water ? WaterStreamRules.MaximumPointLifetime:EmitterRules.MaximumProjectileLifetime;
        _emitterRate.Value=e.ShotsPerSecond; _emitterDuration.Value=e.MaximumSeconds; _emitterShots.Value=e.MaximumShots; _emitterLifetime.Value=e.ProjectileLifetime; _sync=false;
    }
}
