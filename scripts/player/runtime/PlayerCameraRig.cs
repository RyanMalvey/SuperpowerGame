using Godot;
using System.Collections.Generic;
using SuperpowerGame.Abilities.Runtime;
namespace SuperpowerGame.Player;
/// <summary>Shoulder camera and reticle query. The arm retracts around cover; spells originate
/// at the character and converge on the camera's visible hit, with normal spawn sweeps blocking cover.</summary>
public partial class PlayerCameraRig : Node
{
    public SpringArm3D Arm { get; private set; }=null!;
    private PlayerCharacter _owner=null!;
    private Camera3D _camera=null!;
    private PhysicsRayQueryParameters3D _aimRay=null!;
    private readonly List<AbilityBody> _owned=new();
    private readonly Godot.Collections.Array<Rid> _excluded=new();
    public void Initialize(PlayerCharacter owner,Node3D pivot,Camera3D camera)
    {
        _owner=owner; _camera=camera;
        owner.Caster.CastSucceeded+=OnCast;
        _aimRay=new PhysicsRayQueryParameters3D { CollisionMask=PlayerTuning.PlacementMask,
            Exclude=new Godot.Collections.Array<Rid> { owner.GetRid() },HitFromInside=true };
        Arm=new SpringArm3D { Name="CameraArm",SpringLength=PlayerTuning.CameraDistance,
            Position=Vector3.Right*PlayerTuning.CameraShoulder,
            Margin=PlayerTuning.CameraMargin,CollisionMask=PlayerTuning.PlacementMask,
            Shape=new SphereShape3D { Radius=PlayerTuning.CameraRadius } };
        pivot.AddChild(Arm); Arm.AddExcludedObject(owner.GetRid());
        camera.Reparent(Arm,false); camera.Position=Vector3.Back*PlayerTuning.CameraDistance;
    }
    public Vector3 AimFrom(Vector3 origin)
    {
        var forward=-_camera.GlobalBasis.Z;
        // Own spells must not pull aim sideways toward the near face of a held shield
        // or make steering chase the last projectile. Spawn sweeps still collide with them.
        _owned.RemoveAll(b=>!IsInstanceValid(b));
        _excluded.Clear(); _excluded.Add(_owner.GetRid());
        foreach(var body in _owned) if(body.IsAlive) _excluded.Add(body.GetRid());
        _aimRay.Exclude=_excluded;
        _aimRay.From=_camera.GlobalPosition; _aimRay.To=_aimRay.From+forward*PlayerTuning.AimDistance;
        var hit=_owner.GetWorld3D().DirectSpaceState.IntersectRay(_aimRay);
        var target=hit.Count>0 ? hit["position"].AsVector3():_aimRay.To;
        var direction=target-origin;
        // Cover behind the casting origin must block placement rather than turn a spell backwards.
        return direction.LengthSquared()>0.0001f && direction.Dot(forward)>0 ? direction.Normalized():forward;
    }
    private void OnCast(SpellCastInstance cast) { foreach(var body in cast.Members) Track(body); }
    private void Track(AbilityBody body)
    {
        _owned.RemoveAll(b=>!IsInstanceValid(b));
        if(_owned.Count>=PlayerTuning.MaximumAimExclusions || _owned.Contains(body)) return;
        _owned.Add(body); body.SpawnedBody+=Track;
    }
    public override void _ExitTree()
    {
        if(_owner is not null) _owner.Caster.CastSucceeded-=OnCast;
        foreach(var body in _owned) if(IsInstanceValid(body)) body.SpawnedBody-=Track;
        _aimRay?.Dispose();
    }
}
