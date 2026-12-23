using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Runtime;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Sandbox;
public partial class ThreadForge
{
    private VBoxContainer _impulseChoices=null!;
    private OptionButton _impulsePattern=null!;
    private SpinBox _impulseRadius=null!,_impulseStrength=null!,_impulseCone=null!;
    private ImpulseFieldView _impulseView=null!;
    private Label _impulseConeLabel=null!;
    private bool IsImpulse=>Document.Definition.Execution==SpellExecution.Impulse;
    private void BuildImpulseControls(VBoxContainer parent)
    {
        _impulseView=new ImpulseFieldView { Visible=false }; AddChild(_impulseView);
        _impulseChoices=new VBoxContainer(); parent.AddChild(_impulseChoices);
        _impulseChoices.AddChild(new Label { Text="Force pulse / no projectile or created matter",AutowrapMode=TextServer.AutowrapMode.WordSmart });
        _impulsePattern=Choice(_impulseChoices,"Forward cone","Radial / all directions"); _impulsePattern.ItemSelected+=_=>ChangeImpulse();
        SpinBox Number(string text,double min,double max) { _impulseChoices.AddChild(new Label { Text=text }); var number=new SpinBox { MinValue=min,MaxValue=max,Step=0.5 }; _impulseChoices.AddChild(number); number.ValueChanged+=_=>ChangeImpulse(); return number; }
        _impulseRadius=Number("Reach / metres",ImpulseRules.MinimumRadius,ImpulseRules.MaximumRadius);
        _impulseStrength=Number("Impulse / force applied once",ImpulseRules.MinimumStrength,ImpulseRules.MaximumStrength);
        _impulseCone=Number("Cone angle / degrees",ImpulseRules.MinimumConeDegrees,ImpulseRules.MaximumConeDegrees);
        _impulseConeLabel=_impulseChoices.GetChild<Label>(_impulseChoices.GetChildCount()-2);
        _impulseChoices.AddChild(new Label { Text="Cover blocks the pulse. Force only: no direct HP damage. Radial pulses can also push you. No upkeep, charge or activation. Switching clears those settings; your geometry is retained.",AutowrapMode=TextServer.AutowrapMode.WordSmart });
    }
    public void ChooseImpulse(SpellImpulse? field=null)
    {
        bool first=!IsImpulse;
        CancelOutline();
        Document.Replace(SpellImpulseModel.Configure(Document.Definition,field ?? Document.Definition.Impulse));
        Catalog.SetSetup(SpellSetupChoices.Reviewed(Document.Definition)); LoadDocument(); if(first) FrameAll();
        Say("Adjust the pulse under How it works, then Test spell. No shape is required.");
    }
    private void ChangeImpulse()
    {
        if(_sync || !IsImpulse) return;
        ChooseImpulse(new() { Pattern=_impulsePattern.Selected==0 ? ImpulsePattern.Forward:ImpulsePattern.Radial,
            Radius=(float)_impulseRadius.Value,Strength=(float)_impulseStrength.Value,ConeDegrees=(float)_impulseCone.Value });
    }
    private void LoadImpulseControls()
    {
        _sync=true; var field=Document.Definition.Impulse ?? new(); _impulsePattern.Select(field.Pattern==ImpulsePattern.Forward ? 0:1);
        _impulseRadius.Value=field.Radius; _impulseStrength.Value=field.Strength; _impulseCone.Value=field.ConeDegrees;
        _impulseChoices.Visible=IsImpulse; _impulseCone.Visible=_impulseConeLabel.Visible=field.Pattern==ImpulsePattern.Forward; _sync=false;
    }
    private void RefreshImpulseView()
    {
        _impulseView.Visible=IsImpulse && !IsTesting; _objects.Visible=!IsImpulse; _threads.Visible=!IsImpulse; _handle.Visible&=!IsImpulse;
        foreach(var item in _kindControls) item.Button.Visible=!IsImpulse;
        _regularControls.Visible&=!IsImpulse; _continue.Visible&=!IsImpulse; _charge.Disabled=IsImpulse || IsEmitter; _maintain.Disabled=IsImpulse || IsEmitter;
        if(IsImpulse && Document.Compiled is not null) { _impulseView.ShowField(Vector3.Up,Basis.Identity,Document.Definition.Impulse,Document.Compiled?.Cast.Total<=Player.PlayerTuning.ManaCapacity); _hint.Text="An instant force pulse. Open How it works to adjust the field. Right-drag orbits; wheel zooms."; }
    }
}
