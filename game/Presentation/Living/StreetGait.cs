using Godot;
using System;
using System.Collections.Generic;

namespace VLKT.Presentation;

/// <summary>Build a distance-based walk for street extras only. Source GLBs are shared with quest actors.</summary>
internal static class StreetGait
{
    // Ankles, stride / height, and time of left heel strike in the source upper-body cycle.
    private readonly record struct Rig(string Left,string Right,float Stride,float Start,
        string? LeftArm=null,string? RightArm=null, float LeftSole=0,float RightSole=0);
    private static readonly Dictionary<string,Rig> Rigs=new()
    {
        ["4"]=new("bone_b12","bone_b13",.76f,.25f),
        ["3"]=new("bone_b23","bone_b25",.75f,.29f),
        ["36"]=new("bone_new17","bone_new16",.69f,.46f),
        ["31"]=new("bone_b22","bone_b24",.87f,.25f,LeftSole:-.023f,RightSole:.013f),
        ["39"]=new("bone_b68","bone_b70",.82f,.25f,RightSole:.037f),
        ["69"]=new("bone_new20","bone_new21",.82f,0),
        ["lieuvantung"]=new("bone_b19","bone_b21",.80f,.25f),
        // These two Walk clips have no change in sole position.
        ["tonnhilien"]=new("Bone_Foot_L","Bone_Foot_R",.8f,0,"Bone_Arm1_L","Bone_Arm1_R"),
        ["dieptuthu"]=new("Bip0037","Bip0034",.76f,0,"Bip0024","Bip0016",.131f,.133f)
    };

    private readonly record struct Leg(int Thigh,int Shin,int Foot, Transform3D Hip,Transform3D Knee,
        Transform3D Ankle,float Sole,int Shoulder);
    private const int Samples=40;

    public static float Install(string id,Node3D actor,AnimationPlayer player,float height,
        ref string walk,ref string stand,ref string? gesture)
    {
        if (!Rigs.TryGetValue(id,out var rig)) return height;
        var nodes=actor.FindChildren("*","Skeleton3D",true,false);
        if (nodes.Count==0 || nodes[0] is not Skeleton3D skel) return height;
        int left=skel.FindBone(rig.Left), right=skel.FindBone(rig.Right);
        if (left<0 || right<0) return height;
        var root=player.GetNode(player.RootNode);
        var path=root.GetPathTo(skel).ToString();
        var xf=actor.GlobalTransform.AffineInverse()*skel.GlobalTransform;
        Transform3D Pose(int i)=>xf*skel.GetBoneGlobalPose(i);
        player.Play(stand,0);
        player.Seek(0,true);
        Leg Bind(int foot,string? arm,float sole)
        {
            int knee=skel.GetBoneParent(foot),hip=skel.GetBoneParent(knee);
            return new Leg(hip,knee,foot,Pose(hip),Pose(knee),Pose(foot),sole,arm==null ? -1 : skel.FindBone(arm));
        }
        var l=Bind(left,rig.LeftArm,rig.LeftSole);
        var r=Bind(right,rig.RightArm,rig.RightSole);
        int pelvis=skel.GetBoneParent(l.Thigh);
        if (pelvis<0 || pelvis!=skel.GetBoneParent(r.Thigh)) return height;

        // A private library lets idle poses restore joints omitted from the imported animations.
        var clip=(Animation)player.GetAnimation(walk).Duplicate();
        var rest=(Animation)player.GetAnimation(stand).Duplicate();
        var talk=gesture==null ? null : (Animation)player.GetAnimation(gesture).Duplicate();
        var indices=new Dictionary<int,int>();
        void Prepare(int bone,Animation.TrackType type)
        {
            var key=new NodePath(path+":"+skel.GetBoneName(bone));
            int index=clip.FindTrack(key,type);
            if (index<0) { index=clip.AddTrack(type); clip.TrackSetPath(index,key); }
            for (int j=clip.TrackGetKeyCount(index)-1;j>=0;j--) clip.TrackRemoveKey(index,j);
            indices[bone]=index;
            foreach (var idle in new[]{rest,talk})
            {
                if (idle==null || idle.FindTrack(key,type)>=0) continue;
                int i=idle.AddTrack(type);
                idle.TrackSetPath(i,key);
                if (type==Animation.TrackType.Position3D) idle.PositionTrackInsertKey(i,0,skel.GetBonePosePosition(bone));
                else idle.RotationTrackInsertKey(i,0,skel.GetBonePoseRotation(bone));
            }
        }
        Prepare(pelvis,Animation.TrackType.Position3D);
        foreach (var leg in new[]{l,r})
            foreach (int i in new[]{leg.Thigh,leg.Shin,leg.Foot,leg.Shoulder})
                if (i>=0) Prepare(i,Animation.TrackType.Rotation3D);

        float stride=rig.Stride*height;
        player.Play(walk,0);
        for (int j=0;j<=Samples;j++)
        {
            float t=(float)j/Samples;
            double time=t*clip.Length;
            player.Seek(j==Samples ? 0 : time,true);
            float phase=Mathf.PosMod(t-rig.Start,1);
            var a=Pose(l.Thigh).Origin;
            var b=Pose(r.Thigh).Origin;
            var shift=new Vector3(-(a.X+b.X)*.5f,0,
                -(a.Z+b.Z)*.5f-height*.016f*Mathf.Sin(Mathf.Tau*phase));
            var goalL=Target(l,phase,-1);
            var goalR=Target(r,Mathf.PosMod(phase+.5f,1),1);
            // Lower the hips at double support instead of stretching the planted leg.
            shift.Y=Math.Min(Reach(l,a+shift,goalL),Reach(r,b+shift,goalR))-.005f;
            var parent=skel.GetBoneParent(pelvis);
            var basis=parent<0 ? xf.Basis : Pose(parent).Basis;
            clip.PositionTrackInsertKey(indices[pelvis],time,skel.GetBonePosePosition(pelvis)+basis.Inverse()*shift);
            Solve(l,a+shift,goalL,-1);
            Solve(r,b+shift,goalR,1);

            Vector3 Target(Leg leg,float u,int side)
            {
                // During support, local foot travel cancels the exact distance moved by the body.
                float swing=Mathf.Clamp((u-.5f)*2,0,1);
                float x=stride*(.25f-u+Mathf.SmoothStep(0,1,swing));
                float lift=Mathf.Sin(Mathf.Pi*swing);
                return new Vector3(x,leg.Ankle.Origin.Y-leg.Sole+.009f+height*.082f*lift*lift,
                    side*height*(.067f+.012f*lift));
            }

            void Solve(Leg leg,Vector3 hip,Vector3 foot,int side)
            {
                var upper=leg.Knee.Origin-leg.Hip.Origin;
                var lower=leg.Ankle.Origin-leg.Knee.Origin;
                var line=foot-hip;
                var dir=line.Normalized();
                var forward=new Vector3(1,0,side*.085f);
                var bend=(forward-dir*dir.Dot(forward)).Normalized();
                float along=(upper.LengthSquared()-lower.LengthSquared()+line.LengthSquared())/(2*line.Length());
                var knee=hip+dir*along+bend*Mathf.Sqrt(Mathf.Max(0,upper.LengthSquared()-along*along));
                var thigh=new Basis(new Quaternion(upper.Normalized(),(knee-hip).Normalized()))*leg.Hip.Basis;
                var shin=new Basis(new Quaternion(lower.Normalized(),(foot-knee).Normalized()))*leg.Knee.Basis;
                Rotate(leg.Thigh,Pose(pelvis).Basis,thigh);
                Rotate(leg.Shin,thigh,shin);
                Rotate(leg.Foot,shin,leg.Ankle.Basis);
                if (leg.Shoulder>=0)
                {
                    var swing=new Basis(Vector3.Back,side*.31f*Mathf.Cos(Mathf.Tau*phase));
                    Rotate(leg.Shoulder,Pose(skel.GetBoneParent(leg.Shoulder)).Basis,swing*Pose(leg.Shoulder).Basis);
                }
            }
            void Rotate(int bone,Basis parentBasis,Basis desired) =>
                clip.RotationTrackInsertKey(indices[bone],time,(parentBasis.Inverse()*desired).GetRotationQuaternion());
        }
        var library=new AnimationLibrary();
        library.AddAnimation("walk",clip);
        library.AddAnimation("idle",rest);
        if (talk!=null) library.AddAnimation("talk",talk);
        player.AddAnimationLibrary("street",library);
        walk="street/walk";
        stand="street/idle";
        if (talk!=null) gesture="street/talk";
        return stride;
    }

    private static float Reach(Leg leg,Vector3 hip,Vector3 goal)
    {
        float length=leg.Hip.Origin.DistanceTo(leg.Knee.Origin)+leg.Knee.Origin.DistanceTo(leg.Ankle.Origin);
        var delta=hip-goal;
        return Mathf.Sqrt(Mathf.Max(.001f,length*length-delta.X*delta.X-delta.Z*delta.Z))-delta.Y;
    }
}
