using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Sandbox;
/// <summary>Small shape controls reuse the thread construction model; they never change
/// material density or introduce alternate collision rules.</summary>
public partial class ThreadForge
{
    private ThreadOutline DragOutline(Vector2 center,Vector2 end)=>_kind switch {
        ThreadOutlineKind.Rectangle=>ThreadFormModel.Rectangle(_plane,center,end),
        ThreadOutlineKind.Regular=>ThreadFormModel.Regular(_plane,center,center.DistanceTo(end),_sideCount,(end-center).Angle()),
        _=>ThreadFormModel.Circle(_plane,center,center.DistanceTo(end)) };
    public void ChooseSides(int sides)
    {
        _sideCount=Mathf.Clamp(sides,ThreadRules.MinimumSides,ThreadRules.MaximumSides);
        _sync=true; _sides.Value=_sideCount; _sync=false;
        if(Outline is { Kind:ThreadOutlineKind.Regular } old)
        {
            var center=ThreadFormModel.Center(old); var delta=old.Points[0]-center;
            Outline=ThreadFormModel.Regular(old.Plane,center,delta.Length(),_sideCount,delta.Angle());
            _preview.Play(Outline,Section,MaterialPreset.For(Document.Definition.Material).Color,VisualStyle,true,false);
        }
        DrawThreads(); UpdateQuote();
    }
    public void SetSolidForm(ThreadSolidForm form)
    {
        if(!System.Enum.IsDefined(form)) return;
        _solidForm=form; _sync=true; _taper.Value=form==ThreadSolidForm.Pointed ? 0:1; _sync=false;
        if(Outline is not null) PreviewSolid(); else UpdateQuote();
        if(form==ThreadSolidForm.Bladed) Say("Bladed: two beveled faces meet at a cutting edge. Pull gently for a thin blade; Adjust sets exact thickness.");
    }
}
