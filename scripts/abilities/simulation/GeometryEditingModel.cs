using System;
using System.Linq;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;

/// <summary>Editor transforms and picking use the same convex vertices as the runtime.</summary>
public static class GeometryEditingModel
{
    /// <summary>Recover a supporting face from touching geometry, including rotated library pieces.
    /// The gesture keeps this normal fixed, so dragging cannot jump to a different face.</summary>
    public static bool SupportNormal(GeometryPiece piece,System.Collections.Generic.IEnumerable<GeometryPiece> neighbors,out Vector3 normal)
    {
        var points=ConstructGeometryModel.Mesh(piece).Points;
        var center=points.Aggregate(Vector3.Zero,(a,b)=>a+b)/points.Length;
        foreach(var other in neighbors)
        {
            var mesh=ConstructGeometryModel.Mesh(other);
            for(int i=0;i<mesh.Triangles.Length;i+=3)
            {
                var a=mesh.Points[mesh.Triangles[i]];
                var n=(mesh.Points[mesh.Triangles[i+1]]-a).Cross(mesh.Points[mesh.Triangles[i+2]]-a).Normalized();
                float gap=points.Min(p=>(p-a).Dot(n));
                if(Mathf.Abs(gap)>ConstructRules.ContactTolerance*2) continue;
                // A supporting plane alone is insufficient: the face must lie beneath this piece.
                if(RayHit(other,center+n*0.01f,-n,out float distance,out var hitNormal)
                    && hitNormal.Dot(n)>0.999f && Mathf.Abs((center+n*0.01f-n*distance-a).Dot(n))<0.001f)
                { normal=n; return true; }
            }
        }
        normal=Vector3.Zero; return false;
    }
    /// <summary>Grid rounding preserves the support-plane distance, including inclined faces.</summary>
    public static Vector3 SnapOnPlane(Vector3 position,Vector3 normal,float step)
    {
        var rounded=position.Snapped(Vector3.One*step);
        return normal.IsZeroApprox() ? rounded:rounded-normal*(rounded-position).Dot(normal);
    }
    public static Basis Orientation(GeometryPiece piece)
    {
        var basis=(piece.AssemblyBasis*new Basis(Vector3.Right*piece.Stretch.X,Vector3.Up*piece.Stretch.Y,Vector3.Back*piece.Stretch.Z)
            *Basis.FromEuler(piece.Rotation*Mathf.Pi/180)).Orthonormalized();
        if(basis.Determinant()<0) basis.X=-basis.X;
        return basis;
    }
    public static bool IsAxisAlignedBox(GeometryPiece piece)
    {
        if(piece.Primitive!=GeometryPrimitive.Box) return false;
        var vertices=ConstructGeometryModel.Mesh(piece).Points; var min=vertices[0]; var max=min;
        foreach(var p in vertices) { min=min.Min(p); max=max.Max(p); }
        bool End(float value,float a,float b)=>Mathf.Abs(value-a)<0.00001f || Mathf.Abs(value-b)<0.00001f;
        return vertices.All(p=>End(p.X,min.X,max.X) && End(p.Y,min.Y,max.Y) && End(p.Z,min.Z,max.Z));
    }
    public static Vector3 Rotation(GeometryPiece piece)=>Orientation(piece).GetEuler()*180/Mathf.Pi;
    public static GeometryPiece BakeLocalScale(GeometryPiece piece)
    {
        var matrix=piece.AssemblyBasis*new Basis(Vector3.Right*piece.Stretch.X,Vector3.Up*piece.Stretch.Y,Vector3.Back*piece.Stretch.Z)
            *Basis.FromEuler(piece.Rotation*Mathf.Pi/180);
        var lengths=new Vector3(matrix.X.Length(),matrix.Y.Length(),matrix.Z.Length());
        if(lengths.X<0.00001f || lengths.Y<0.00001f || lengths.Z<0.00001f) return piece;
        var rotation=new Basis(matrix.X/lengths.X,matrix.Y/lengths.Y,matrix.Z/lengths.Z);
        var size=piece.Size*lengths;
        // Sheared pieces retain their affine frame. Ordinary assembly scaling becomes
        // visible local dimensions in the inspector instead of a hidden parent scale.
        if(Mathf.Abs(rotation.X.Dot(rotation.Y))>0.00001f || Mathf.Abs(rotation.X.Dot(rotation.Z))>0.00001f
            || Mathf.Abs(rotation.Y.Dot(rotation.Z))>0.00001f || size.X<0.08f || size.Y<0.08f || size.Z<0.08f || size.X>AbilityRules.MaximumDimension || size.Y>AbilityRules.MaximumDimension || size.Z>AbilityRules.MaximumDimension) return piece;
        var sign=Vector3.One; if(rotation.Determinant()<0) { rotation.X=-rotation.X; sign.X=-1; }
        return piece with { Size=size,Rotation=Vector3.Zero,Stretch=sign,AssemblyBasis=rotation };
    }
    public static GeometryPiece Rotate(GeometryPiece piece,Vector3 degrees)
    {
        var desired=Basis.FromEuler(degrees*Mathf.Pi/180); var current=Orientation(piece);
        return current.IsEqualApprox(desired) ? piece:piece with { AssemblyBasis=desired*current.Inverse()*piece.AssemblyBasis };
    }
    public static bool RayHit(GeometryPiece piece,Vector3 origin,Vector3 direction,out float distance,out Vector3 normal)
    {
        var mesh=ConstructGeometryModel.Mesh(piece); float enter=0,exit=float.PositiveInfinity; normal=Vector3.Zero;
        for(int i=0;i<mesh.Triangles.Length;i+=3)
        {
            var a=mesh.Points[mesh.Triangles[i]]; var b=mesh.Points[mesh.Triangles[i+1]]; var c=mesh.Points[mesh.Triangles[i+2]];
            var n=(b-a).Cross(c-a).Normalized(); float numerator=n.Dot(a-origin),denominator=n.Dot(direction);
            if(Mathf.Abs(denominator)<0.000001f) { if(numerator< -0.00001f) { distance=0; return false; } continue; }
            float t=numerator/denominator;
            if(denominator<0) { if(t>enter) { enter=t; normal=n; } } else exit=Mathf.Min(exit,t);
            if(enter>exit+0.00001f) { distance=0; return false; }
        }
        distance=enter; return exit>=0 && enter>=0;
    }
    public static bool RayPlane(Vector3 origin,Vector3 direction,Vector3 point,Vector3 normal,out Vector3 hit)
    {
        float denominator=direction.Dot(normal); hit=point;
        if(Mathf.Abs(denominator)<0.000001f) return false;
        float t=(point-origin).Dot(normal)/denominator;
        if(t<0) return false; hit=origin+direction*t; return true;
    }
}

/// <summary>Uncommitted library placement. Preview transforms never mutate the document/library.</summary>
public sealed class GeometryPlacementDraft
{
    public ConstructGeometry Source { get; }
    public Vector3 Size { get; set; }
    public Vector3 Position { get; set; }
    public Vector3 Rotation { get; set; }
    public bool Single=>Source.Pieces.Count==1;
    private readonly ConstructBake _baked;
    public GeometryPiece Piece { get; set; }
    public GeometryPlacementDraft(ConstructGeometry source,Vector3 position)
    {
        Source=source; _baked=ConstructGeometryModel.Bake(source); Piece=GeometryEditingModel.BakeLocalScale(source.Pieces[0]);
        Size=Single ? Piece.Size:_baked.Size; Position=position; Rotation=Single ? GeometryEditingModel.Rotation(Piece):Vector3.Zero;
    }
    public ConstructGeometry Geometry()
    {
        if(Single) return new(new[]{GeometryEditingModel.Rotate(Piece with { Size=Size,Position=Position },Rotation)});
        var scale=Size/_baked.Size; var rotation=Basis.FromEuler(Rotation*Mathf.Pi/180);
        var stretch=new Basis(Vector3.Right*scale.X,Vector3.Up*scale.Y,Vector3.Back*scale.Z);
        return new(Source.Pieces.Select(p=>GeometryEditingModel.BakeLocalScale(p with { Position=Position+rotation*((p.Position-_baked.Center)*scale),AssemblyBasis=rotation*stretch*p.AssemblyBasis })));
    }
    public void SnapToSurface(Vector3 hit,Vector3 normal)
    {
        Position=Vector3.Zero;
        var points=Geometry().Pieces.SelectMany(p=>ConstructGeometryModel.Mesh(p).Points);
        float support=points.Min(p=>p.Dot(normal)); Position=hit-normal*support;
    }
}
