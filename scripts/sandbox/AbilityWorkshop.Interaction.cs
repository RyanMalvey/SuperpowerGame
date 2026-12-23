using System;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Sandbox;
public partial class AbilityWorkshop
{
    private enum EditorDrag { None, Orbit, Pan, Move }
    private EditorDrag _pointerDrag;
    private WorkshopCameraController _cameraRig=null!;
    private GeometryPlacementDraft? _placement;
    private string _placementName="";
    private bool _followPointer,_pointerSurfaceLocked;
    private int _libraryPointer=-1;
    private bool _libraryDragging;
    private Vector2 _libraryPress;
    private Vector3 _pointerDragPlane,_pointerDragNormal,_grabOffset,_placementSurfaceNormal;
    private float _refreshTime;
    private PanelContainer _inspector=null!;
    private HBoxContainer _pieceActions=null!;
    private Label _inspectorTitle=null!,_hint=null!;
    private VBoxContainer _placementActions=null!,_shapeDetails=null!,_chargeWeights=null!;
    private CheckBox _surfaceSnap=null!;
    private Button _confirm=null!;
    private readonly System.Collections.Generic.List<VBoxContainer> _transformPages=new();
    public bool IsPlacing=>_placement is not null;
    public Rect2 EditingArea
    {
        get { var size=GetViewport().GetVisibleRect().Size; return new(new(310,116),new(Mathf.Max(100,size.X-310-(_inspector?.Visible==true ? 310:12)),Mathf.Max(100,size.Y-296))); }
    }
    // Library gestures are tracked across the sidebar/view boundary. The uncommitted
    // placement remains the same object used by double-click and numerical placement.
    private void LibraryInput(InputEvent input)
    {
        if(input is not InputEventMouseButton { Pressed:true,ButtonIndex:MouseButton.Left } mouse || _placement is not null) return;
        int index=_libraryList.GetItemAtPosition(mouse.Position,true);
        if(index<0) return;
        _libraryIndex=index;
        if(mouse.DoubleClick)
        {
            _libraryPointer=-1;
            if(BeginPlacement(index) && Document.Definition.Geometry!.Pieces.Count==0) ConfirmPlacement();
            _libraryList.AcceptEvent();
        }
        else { _libraryPointer=index; _libraryPress=_libraryList.GetGlobalRect().Position+mouse.Position; }
    }
    public override void _Input(InputEvent input)
    {
        if(_libraryPointer>=0)
        {
            if(input is InputEventMouseMotion libraryMotion)
            {
                if(!_libraryDragging && libraryMotion.Position.DistanceTo(_libraryPress)>8)
                {
                    _libraryDragging=BeginPlacement(_libraryPointer);
                    if(!_libraryDragging) _libraryPointer=-1;
                }
                if(_libraryDragging)
                {
                    if(EditingArea.HasPoint(libraryMotion.Position)) PositionPlacement(libraryMotion.Position);
                    GetViewport().SetInputAsHandled(); return;
                }
            }
            if(input is InputEventMouseButton { Pressed:false,ButtonIndex:MouseButton.Left } release)
            {
                bool dragging=_libraryDragging; _libraryPointer=-1; _libraryDragging=false;
                if(dragging)
                {
                    if(EditingArea.HasPoint(release.Position)) { PositionPlacement(release.Position); ConfirmPlacement(); }
                    else CancelPlacement();
                    GetViewport().SetInputAsHandled(); return;
                }
            }
        }
        if(input is InputEventMouseMotion motion && _pointerDrag!=EditorDrag.None)
        {
            if(_pointerDrag==EditorDrag.Orbit) _cameraRig.Orbit(motion.Relative);
            else if(_pointerDrag==EditorDrag.Pan) _cameraRig.Pan(motion.Relative,GetViewport().GetVisibleRect().Size.Y);
            else MoveSelection(motion.Position);
            _cameraRig.Apply(EditingArea); GetViewport().SetInputAsHandled(); return;
        }
        if(input is InputEventMouseButton { Pressed:false } mouse && _pointerDrag!=EditorDrag.None
            && mouse.ButtonIndex is MouseButton.Left or MouseButton.Right or MouseButton.Middle)
        { EndDrag(false); GetViewport().SetInputAsHandled(); return; }
        if(input is not InputEventKey { Pressed:true,Echo:false } key) return;
        if(key.PhysicalKeycode==Key.Escape && (_placement is not null || _pointerDrag!=EditorDrag.None))
        { if(_placement is not null) CancelPlacement(); EndDrag(true); GetViewport().SetInputAsHandled(); return; }
        if(key.CtrlPressed || key.MetaPressed)
        {
            if(key.PhysicalKeycode==Key.Z) { EndDrag(true); History(key.ShiftPressed); }
            else if(key.PhysicalKeycode==Key.Y) { EndDrag(true); History(true); }
            else return;
            GetViewport().SetInputAsHandled();
        }
    }
    public override void _UnhandledInput(InputEvent input)
    {
        if(input is InputEventKey { Pressed:true,Echo:false,PhysicalKeycode:Key.F })
        { FrameSelection(); GetViewport().SetInputAsHandled(); return; }
        if(input is InputEventMouseMotion motion && _placement is not null && _followPointer && EditingArea.HasPoint(motion.Position))
        { PositionPlacement(motion.Position); GetViewport().SetInputAsHandled(); return; }
        if(input is not InputEventMouseButton { Pressed:true } mouse || !EditingArea.HasPoint(mouse.Position)) return;
        if(mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
        { _cameraRig.Zoom(mouse.ButtonIndex==MouseButton.WheelUp ? 1:-1); _cameraRig.Apply(EditingArea); }
        else if(mouse.ButtonIndex==MouseButton.Middle || mouse.ShiftPressed && mouse.ButtonIndex==MouseButton.Right)
            _pointerDrag=EditorDrag.Pan;
        else if(mouse.ButtonIndex==MouseButton.Right) _pointerDrag=EditorDrag.Orbit;
        else if(mouse.ButtonIndex==MouseButton.Left)
        {
            if(_placement is not null) { if(_followPointer) PositionPlacement(mouse.Position); ConfirmPlacement(); }
            else
            {
                Flush(); int selected=Pick(mouse.Position,out var hit,out _, -1);
                if(selected>=0) { _piece=selected; LoadDocument(); }
                if(selected>=0)
                {
                    var pieces=Document.Definition.Geometry!.Pieces;
                    _pointerDrag=EditorDrag.Move; _pointerDragPlane=hit; _pointerDragNormal=_camera.GlobalBasis.Z;
                    _pointerSurfaceLocked=false;
                    if(_surfaceSnap.ButtonPressed && GeometryEditingModel.SupportNormal(pieces[_piece],pieces.Where((_,i)=>i!=_piece),out var support))
                    { _pointerDragNormal=support; _pointerSurfaceLocked=true; }
                    if(GeometryEditingModel.RayPlane(_camera.ProjectRayOrigin(mouse.Position),_camera.ProjectRayNormal(mouse.Position),_pointerDragPlane,_pointerDragNormal,out var grab))
                        _grabOffset=pieces[_piece].Position-grab;
                    else _grabOffset=pieces[_piece].Position-hit;
                    Document.BeginEdit();
                }
            }
        }
        else return;
        GetViewport().SetInputAsHandled();
    }
    public override void _Notification(int what)
    {
        if(what!=NotificationWMWindowFocusOut) return;
        _libraryPointer=-1;
        if(_libraryDragging) { _libraryDragging=false; CancelPlacement(); }
        if(_pointerDrag!=EditorDrag.None) EndDrag(true);
    }
    private void EndDrag(bool cancel)
    {
        if(_pointerDrag==EditorDrag.Move)
        {
            Flush(); if(cancel) Document.CancelEdit(); else Document.CommitEdit(); LoadDocument();
        }
        _pointerDrag=EditorDrag.None;
    }
    private int Pick(Vector2 pixel,out Vector3 point,out Vector3 normal,int ignore)
    {
        var origin=_camera.ProjectRayOrigin(pixel); var direction=_camera.ProjectRayNormal(pixel);
        float nearest=float.PositiveInfinity; int selected=-1; normal=Vector3.Up; point=_cameraRig.Pivot;
        var pieces=Document.Definition.Geometry!.Pieces;
        for(int i=0;i<pieces.Count;i++) if(i!=ignore && GeometryEditingModel.RayHit(pieces[i],origin,direction,out float distance,out var n) && distance<nearest)
        { nearest=distance; selected=i; normal=n; point=origin+direction*distance; }
        return selected;
    }
    private void MoveSelection(Vector2 pixel)
    {
        if(!_pointerSurfaceLocked && _surfaceSnap.ButtonPressed && Pick(pixel,out var surface,out var normal,_piece)>=0 && normal.LengthSquared()>0.5f)
        {
            var piece=Document.Definition.Geometry!.Pieces[_piece];
            float support=ConstructGeometryModel.Mesh(piece).Points.Min(p=>(p-piece.Position).Dot(normal));
            _pointerDragPlane=surface; _pointerDragNormal=normal; _grabOffset=-normal*support;
            _pointerSurfaceLocked=true;
        }
        if(!GeometryEditingModel.RayPlane(_camera.ProjectRayOrigin(pixel),_camera.ProjectRayNormal(pixel),_pointerDragPlane,_pointerDragNormal,out var onPlane)) return;
        var position=onPlane+_grabOffset;
        if(_snap.ButtonPressed)
        {
            // Snap tangential movement only; rounding XYZ must not lift a shape off a sloped face.
            position=GeometryEditingModel.SnapOnPlane(position,_pointerDragNormal,ConstructRules.GridStep);
        }
        if(position.Abs().X>16 || position.Abs().Y>16 || position.Abs().Z>16) return;
        _sync=true; Set(_position,position); _sync=false; _dirty=true;
    }
    public bool BeginPlacement(int libraryIndex)
    {
        if(libraryIndex<0 || libraryIndex>=Catalog.Library.Count || _placement is not null) return false;
        Flush(); var entry=Catalog.Library[libraryIndex]; return StartPlacement(entry.Geometry,entry.Name);
    }
    private bool StartPlacement(ConstructGeometry geometry,string name)
    {
        if(Document.Definition.Geometry!.Pieces.Count+geometry.Pieces.Count>ConstructRules.MaximumPieces) { Say("Eight-piece limit reached."); return false; }
        EndDrag(false); _placementSurfaceNormal=Vector3.Zero; _placement=new(geometry,Document.Definition.Geometry!.Pieces.Count==0 ? Vector3.Zero:_cameraRig.Pivot); _placementName=name; _followPointer=true;
        ChangeStage(0,false); LoadPlacementControls(); ShowTransform(0); UpdatePreview();
        Say("Move into the preview, then click to place. Or enter an exact position and press Place shape. Esc cancels."); return true;
    }
    public void SetPlacementTransform(Vector3 size,Vector3 position,Vector3 rotation)
    {
        if(_placement is null || !size.IsFinite() || !position.IsFinite() || !rotation.IsFinite()) return;
        _placement.Size=size; _placement.Position=position; _placement.Rotation=rotation; _followPointer=false;
        LoadPlacementControls(); UpdatePreview();
    }
    private void LoadPlacementControls()
    {
        if(_placement is null) return;
        _sync=true; _followToggle.ButtonPressed=_followPointer; Set(_size,_placement.Size); Set(_position,_placement.Position); Set(_rotation,_placement.Rotation);
        _primitive.Select((int)_placement.Piece.Primitive); _sides.Value=_placement.Piece.Sides; _taper.Value=_placement.Piece.TopScale; _sync=false;
    }
    private void PositionPlacement(Vector2 pixel)
    {
        if(_placement is null) return;
        if(Document.Definition.Geometry!.Pieces.Count==0) { _placement.Position=Vector3.Zero; LoadPlacementControls(); _dirty=true; return; }
        _placementSurfaceNormal=Vector3.Zero;
        if(_surfaceSnap.ButtonPressed && Pick(pixel,out var hit,out var normal,-1)>=0 && normal.LengthSquared()>0.5f)
        { _placement.SnapToSurface(hit,normal); _placementSurfaceNormal=normal; }
        else if(GeometryEditingModel.RayPlane(_camera.ProjectRayOrigin(pixel),_camera.ProjectRayNormal(pixel),_cameraRig.Pivot,_camera.GlobalBasis.Z,out var point)) _placement.Position=point;
        _placement.Position=_placement.Position.Clamp(Vector3.One*-16,Vector3.One*16);
        if(_snap.ButtonPressed) _placement.Position=GeometryEditingModel.SnapOnPlane(_placement.Position,_placementSurfaceNormal,ConstructRules.GridStep);
        LoadPlacementControls(); _dirty=true;
    }
    public bool ConfirmPlacement()
    {
        if(_placement is null) return false;
        Flush(); var addition=_placement.Geometry();
        if(!ConstructGeometryModel.IsValid(addition)) { Say("Choose valid dimensions before placing."); return false; }
        var old=Document.Definition.Geometry!; _piece=old.Pieces.Count; _placement=null;
        EditPieces(old.Pieces.Concat(addition.Pieces)); Say("Shape placed. Select it in the view to resize or move it."); return true;
    }
    public void CancelPlacement()
    { _libraryPointer=-1; _libraryDragging=false; if(_placement is null) return; Flush(); _placement=null; _followPointer=false; LoadDocument(); Say("Placement canceled; no shape was added."); }
    public void FrameAll()
    { if(Document.Definition.Geometry!.Pieces.Count==0) { _cameraRig.Frame(Vector3.Zero,Vector3.One); _cameraRig.Apply(EditingArea); return; } var bake=ConstructGeometryModel.Bake(Document.Definition.Geometry!); _cameraRig.Frame(bake.Center,bake.Size); _cameraRig.Apply(EditingArea); }
    private void FrameSelection()
    {
        if(_placement is null && _piece<0) { FrameAll(); return; }
        var geometry=_placement?.Geometry() ?? new ConstructGeometry(new[]{Document.Definition.Geometry!.Pieces[_piece]});
        var bake=ConstructGeometryModel.Bake(geometry); _cameraRig.Frame(bake.Center,bake.Size); _cameraRig.Apply(EditingArea);
    }
    private void RenderGeometry()
    {
        foreach(var mesh in _meshes) { RemoveChild(mesh); mesh.QueueFree(); } _meshes.Clear();
        var color=MaterialPreset.For(Document.Definition.Material).Color;
        void Draw(GeometryPiece piece,Color tint,bool ghost)
        {
            var resource=ConstructGeometryAdapter.Create(new(new[]{piece})); resource.Shape.Dispose();
            var material=new StandardMaterial3D { AlbedoColor=tint,Roughness=0.7f,CullMode=BaseMaterial3D.CullModeEnum.Disabled };
            if(ghost) { material.Transparency=BaseMaterial3D.TransparencyEnum.Alpha; material.ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded; }
            var mesh=new MeshInstance3D { Mesh=resource.Mesh,MaterialOverride=material }; AddChild(mesh); _meshes.Add(mesh);
            if(ghost)
            {
                var data=ConstructGeometryModel.Mesh(piece); var wire=new ImmediateMesh();
                var center=data.Points.Aggregate(Vector3.Zero,(a,b)=>a+b)/data.Points.Length;
                wire.SurfaceBegin(Mesh.PrimitiveType.Lines,new StandardMaterial3D { AlbedoColor=new(0.1f,1,1),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded });
                for(int i=0;i<data.Triangles.Length;i+=3) for(int edge=0;edge<3;edge++)
                { wire.SurfaceAddVertex(center+(data.Points[data.Triangles[i+edge]]-center)*1.001f); wire.SurfaceAddVertex(center+(data.Points[data.Triangles[i+(edge+1)%3]]-center)*1.001f); }
                wire.SurfaceEnd(); var outline=new MeshInstance3D { Mesh=wire }; AddChild(outline); _meshes.Add(outline);
            }
        }
        var pieces=Document.Definition.Geometry!.Pieces;
        for(int i=0;i<pieces.Count;i++) Draw(pieces[i],i==_piece && _placement is null ? color.Lerp(new(0.25f,0.9f,1),0.35f):color,false);
        if(_placement is not null) foreach(var piece in _placement.Geometry().Pieces) Draw(piece,new(0.15f,0.9f,1,0.45f),true);
    }
    private void UpdateInspectorVisibility()
    {
        _inspector.Visible=_stages[0].Visible && (_placement is not null || _piece>=0);
        _placementActions.Visible=_placement is not null;
        _inspectorTitle.Text=_placement is null ? (_piece<0 ? "Select a shape from the library":$"Selected piece {_piece+1}"):$"Place {_placementName}";
        _pieceActions.Visible=_placement is null && _piece>=0;
        _primitive.Disabled=_placement is { Single:false };
        var kind=(GeometryPrimitive)_primitive.Selected;
        _shapeDetails.Visible=_placement is not { Single:false } && kind is GeometryPrimitive.Prism or GeometryPrimitive.Pyramid or GeometryPrimitive.Cone;
        _sides.GetParent<Control>().Visible=kind is GeometryPrimitive.Prism or GeometryPrimitive.Pyramid;
        _taper.GetParent<Control>().Visible=kind is GeometryPrimitive.Pyramid or GeometryPrimitive.Cone;
        _chargeWeights.Visible=(SpellChargeTarget)_charge.GetSelectedId()==SpellChargeTarget.Volume;
        _anchor.Disabled=_appearance.Selected<2;
        _hint.Text=_placement is not null ? "PLACING: move mouse / click to place / Esc to cancel\nRight drag orbit | Middle or Shift+right drag pan | Wheel zoom"
            : "Left drag a piece along its snapped face; click a piece to edit it.\nRight drag orbit | Middle or Shift+right drag pan | Wheel zoom | F frame selection";
    }
    private void ChangeStage(int index,bool cancel=true)
    {
        if(cancel) CancelPlacement(); EndDrag(false); Flush();
        for(int i=0;i<_stages.Count;i++) { _stages[i].Visible=i==index; _stageButtons[i].ButtonPressed=i==index; }
        UpdateInspectorVisibility(); _cameraRig.Apply(EditingArea);
    }
    private void ShowTransform(int index)
    { for(int i=0;i<_transformPages.Count;i++) _transformPages[i].Visible=i==index; }
}
