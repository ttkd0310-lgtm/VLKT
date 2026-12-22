extends Node3D
# Small swallows. The humerus and outer flight feathers have different wing beats.
var birds=[]
var body_mesh
var dark
var wing
var tip
var flock_time=0.
var source=Vector3.ZERO
var takeoff=0.
var launch_dir=Vector3.RIGHT
var last_seen=false
var opacity=0.
var retry=0.
var rng=RandomNumberGenerator.new()

func tri_mesh(points,col):
    var mat=StandardMaterial3D.new()
    mat.albedo_color=col
    mat.cull_mode=BaseMaterial3D.CULL_DISABLED
    mat.roughness=.83
    mat.backlight_enabled=true
    mat.backlight=col*.18
    var s=SurfaceTool.new()
    s.begin(Mesh.PRIMITIVE_TRIANGLES)
    for p in points:s.add_vertex(p)
    s.generate_normals()
    s.set_material(mat)
    return s.commit()

func part(parent,mesh,offset=Vector3.ZERO):
    var m=MeshInstance3D.new()
    m.mesh=mesh
    m.position=offset
    parent.add_child(m)
    return m

func _ready():
    rng.seed=63119
    var charcoal=Color("203246")
    body_mesh=SphereMesh.new()
    body_mesh.radius=.069
    body_mesh.height=.14
    body_mesh.radial_segments=10
    body_mesh.rings=5
    var mat=StandardMaterial3D.new()
    mat.albedo_color=Color("bbc4bb")
    body_mesh.material=mat
    var head=body_mesh.duplicate()
    head.material=mat.duplicate()
    head.material.albedo_color=charcoal
    var tail=tri_mesh([Vector3(-.043,.01,.06),Vector3(-.14,.035,.34),Vector3(.03,0,.14),
        Vector3(.043,.01,.06),Vector3(-.03,0,.14),Vector3(.14,.035,.34)],charcoal)
    var beak=tri_mesh([Vector3(-.04,0,0),Vector3(0,0,-.10),Vector3(.04,0,0)],Color("ae6d36"))
    wing=tri_mesh([Vector3(0,0,-.085),Vector3(.223,0,-.11),Vector3(0,0,.086),
        Vector3(.223,0,-.11),Vector3(.22,.01,.055),Vector3(0,0,.086)],charcoal)
    tip=tri_mesh([Vector3(.003,0,-.11),Vector3(.244,-.03,.109),Vector3(0,.01,.055),
        Vector3(.001,.01,.046),Vector3(.199,-.034,.13),Vector3(.116,-.019,.002)],Color("324663"))
    for i in range(6):
        var b=Node3D.new()
        add_child(b)
        part(b,body_mesh).scale=Vector3(1.1,.91,2.57)
        part(b,head,Vector3(0,.03,-.137)).scale=Vector3.ONE*.91
        part(b,tail)
        part(b,beak,Vector3(0,.03,-.166))
        var joints=[]
        for side in [-1,1]:
            var joint=part(b,wing,Vector3(.032*side,.034,0))
            joint.scale.x=side
            var feather=part(joint,tip,Vector3(.22,0,0))
            joints.append([joint,feather,side])
        b.visible=false
        birds.append([b,joints,Vector3(rng.randf_range(-1.8,1.8),0,rng.randf_range(-1.2,1.2)),i*.87])

func settle(focus,world):
    # Retain each ground height through take-off and the return glide.
    for offset in [Vector3(-4.5,0,.25),Vector3(4,0,1),Vector3(0,0,5),Vector3(0,0,-4)]:
        var spot=world.Perch(focus+offset)
        if not spot.is_finite():continue
        var occupied=[]
        for f in birds:
            var p=world.Perch(spot+f[2])
            for q in occupied:
                if p.distance_squared_to(q)<.27:p=Vector3.INF
            f[0].visible=p.is_finite()
            if not f[0].visible:continue
            occupied.append(p)
            f[0].position=p
            if f.size()==4:f.append(p)
            else:f[4]=p
        if occupied.size()>=3:
            source=spot
            flock_time=0.
            takeoff=0.
            return true
    return false

func update(dt,focus,hero,active,world):
    retry-=dt
    if last_seen and source.distance_to(focus)>38.:
        last_seen=false
        opacity=0.
    if active and not last_seen and retry<=0.:
        last_seen=settle(focus,world)
        retry=1.
    opacity=move_toward(opacity,1. if active and last_seen else 0.,dt*2.)
    visible=opacity>0.
    if not visible:
        last_seen=false
        return
    flock_time+=dt
    if takeoff==0. and (hero.distance_to(source)<3.7 or flock_time>3.5):
        launch_dir=(source-hero)*Vector3(1,0,1)
        if launch_dir.length()<.1:launch_dir=Vector3.LEFT
        launch_dir=launch_dir.normalized()
        takeoff=flock_time
    for f in birds:
        var n=f[0]
        if not n.visible:continue
        var a=f[3]
        var t=flock_time
        var u=max(0.,t-takeoff-a*.081) if takeoff>0. else 0.
        var home=f[4]
        var returning=smoothstep(15.2,19.7,u)
        var flight=smoothstep(0.,.42,u)*(1.-smoothstep(19.25,19.7,u))
        var angle=u*.51+a*.105
        var orbit=Vector3(sin(angle)*9.5,8.1+.3*a+.72*sin(2.3*angle+a),cos(angle)*6.)
        var glide=smoothstep(.8,3.7,u)
        var burst=launch_dir*(min(u,2.)*2.35)+Vector3.UP*(1.-exp(-u*1.39))*(7.65+.18*a)
        var rest=home+Vector3.UP*.081
        var target=(rest+burst).lerp(source+orbit+f[2],glide)
        target=target.lerp(rest,returning)
        target.y+=sin(returning*PI)*1.16
        var dir=target-n.position
        n.position=target
        var yaw=atan2(-dir.x,-dir.z) if dir.length_squared()>1e-9 and u>0 else a
        n.rotation.y=lerp_angle(n.rotation.y,yaw,1.-exp(-11.*dt))
        n.rotation.x=.24*sin(t*4.+a)*(1.-flight)+.42*flight*(1.-glide)
        n.rotation.z=-.23*cos(angle)*glide*flight
        var cycle=t*(26.+.34*a)+a
        var beat=1.-.82*glide*smoothstep(-.2,.54,cos(u*1.75+a))
        for j in f[1]:
            j[0].rotation.y=lerp(-1.20,-.05,flight)*j[2]
            j[0].rotation.z=j[2]*lerp(-.22,.16+.72*sin(cycle)*beat,flight)
            j[1].rotation.z=-.26+.44*sin(cycle-.9)*beat*flight
        n.scale=Vector3.ONE*(.72+.07*cos(a))*opacity
    if takeoff>0. and flock_time-takeoff>20.3:
        flock_time=0.
        takeoff=0.

