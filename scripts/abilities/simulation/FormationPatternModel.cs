using System;
using System.Collections.Generic;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Simulation;
/// <summary>Deterministic bounded reverse-fracture web. Presentation only: no recipes,
/// collision shapes, wallets or lifecycle changes. Another pattern can replace this trace.</summary>
public static class FormationPatternModel
{
    public static IReadOnlyList<FormationStrand> Trace(ThreadOutline outline)
    {
        var result=new List<FormationStrand>(); if(!ThreadFormModel.IsValid(outline)) return result;
        var boundary=new List<Vector2>();
        for(int i=0;i<outline.Points.Count;i++)
        {
            boundary.Add(outline.Points[i]);
            if(outline.Points.Count<=4) boundary.Add((outline.Points[i]+outline.Points[(i+1)%outline.Points.Count])/2);
        }
        int count=boundary.Count; var center=ThreadFormModel.Center(outline); var previous=new Vector3[count];
        Array.Fill(previous,outline.Plane.At(center));
        for(int ring=1;ring<=ThreadRules.WebRings;ring++)
        {
            float t=ring/(float)ThreadRules.WebRings; var current=new Vector3[count];
            for(int i=0;i<count;i++)
            {
                var delta=boundary[i]-center;
                var jitter=ring==ThreadRules.WebRings ? Vector2.Zero:new Vector2(-delta.Y,delta.X)*Mathf.Sin(i*13.7f+ring*8.3f)*0.11f;
                current[i]=outline.Plane.At(center+delta*t+jitter);
            }
            for(int i=0;i<count;i++)
            {
                float arrival=(ring-1)/(float)ThreadRules.WebRings*0.65f+(i%3)*0.025f;
                result.Add(new(previous[i],current[i],arrival));
                result.Add(new(current[i],current[(i+1)%count],arrival+0.05f));
                if(ring>1) result.Add(new(previous[i],current[(i+1)%count],arrival+0.08f));
            }
            previous=current;
        }
        return result.AsReadOnly();
    }
}
