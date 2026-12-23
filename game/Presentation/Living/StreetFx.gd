extends Node3D
var land
var birds=preload("res://Presentation/Living/flock.gd").new()
var tracks=preload("res://Presentation/Living/Tracks.gd").new()
var ferry=preload("res://Presentation/Living/Ferry.gd").new()
var stalls=[]
var smoke=[]
var wood=StandardMaterial3D.new()
var silk=preload("res://Presentation/Living/silk.gdshader")
var haze=preload("res://Presentation/Living/haze.gdshader")
var now=0.
var last_focus=Vector3.INF
var street_visible=false

func setup(manager):
    land=manager
    add_child(birds)
    add_child(tracks)
    var landing=land.MapPointFlat(Vector2(ferry.berth.x,ferry.berth.z))
    ferry.berth=Vector3(landing.x,ferry.berth.y,landing.y)
    add_child(ferry)
    wood.albedo_color=Color("56291c")
    wood.roughness=.81
    # Market crossbeams with hanging door cloth, and freestanding pennants at gates.
    for pt in [Vector2(-305.55,324.05),Vector2(100.6,-86.),Vector2(182.2,386.8),Vector2(329.,-78.5)]:
        textile(land.MapPointFlat(pt),true)
    for pt in [Vector2(-332.15,325.36),Vector2(-318.4,337.8),Vector2(-300.39,325.4),Vector2(-332.6,344.7),
        Vector2(-293.,342.),Vector2(106.2,-80.6),Vector2(70.,-73.),Vector2(135.75,-68.4),Vector2(334.,-70.6),
        Vector2(-77.,321.),Vector2(189.7,422.7),Vector2(238.4,243.8),Vector2(306.8,376.3),Vector2(408.1,465.2),
        Vector2(-39.,-405.),Vector2(-212.,-239.)]:
        textile(land.MapPointFlat(pt),false)
    for q in [Vector3(-307.,5.25,332.7),Vector3(-305.8,3.8,320.9),Vector3(-348.,5.9,366.),Vector3(-361.,5.6,320.),
        Vector3(59.,4.45,-76.),Vector3(111.,4.1,-82.),Vector3(326.,4.5,-84.),Vector3(399.,4.3,462.),
        Vector3(173.,4.5,387.),Vector3(248.,4.75,235.),Vector3(-70.,3.,321.)]:
        var at=land.MapPointFlat(Vector2(q.x,q.z))
        chimney(Vector3(at.x,q.y,at.y))

func prop(parent,mesh,where):
    var n=MeshInstance3D.new()
    n.mesh=mesh
    n.position=where
    parent.add_child(n)
    return n

func beam(parent,where,extent):
    var box=BoxMesh.new()
    box.size=extent
    box.material=wood
    prop(parent,box,where)

func textile(p,curtain):
    var group=Node3D.new()
    add_child(group)
    group.visible=false
    group.position=Vector3(p.x,land.SampleActorHeight(p.x,p.y),p.y)
    stalls.append(group)
    var material=ShaderMaterial.new()
    material.shader=silk
    material.set_shader_parameter("phase",p.x+p.y)
    material.set_shader_parameter("curtain",curtain)
    material.set_shader_parameter("dye",Color("17605c") if curtain else Color("9b1d28"))
    var fabric=QuadMesh.new()
    fabric.material=material
    fabric.subdivide_width=18
    fabric.subdivide_depth=10
    if curtain:
        beam(group,Vector3(0,3.01,0),Vector3(3.46,.09,.095))
        for side in [-1,1]:
            beam(group,Vector3(side*1.57,1.5,0),Vector3(.08,3.,.088))
        fabric.size=Vector2(.73,1.03)
        for k in range(4):prop(group,fabric,Vector3((k-1.5)*.765,2.5,.013))
    else:
        beam(group,Vector3(0,2.27,0),Vector3(.08,4.54,.08))
        fabric.size=Vector2(1.86,1.26)
        prop(group,fabric,Vector3(.92,3.7,0))

func chimney(p):
    var col=MultiMeshInstance3D.new()
    var m=MultiMesh.new()
    m.transform_format=MultiMesh.TRANSFORM_3D
    var quad=QuadMesh.new()
    quad.size=Vector2.ONE
    var material=ShaderMaterial.new()
    material.shader=haze
    material.set_shader_parameter("phase",p.x)
    quad.material=material
    m.mesh=quad
    m.instance_count=17
    for k in range(17):m.set_instance_transform(k,Transform3D.IDENTITY)
    m.custom_aabb=AABB(Vector3(-3,-1,-3),Vector3(10,8,6))
    col.multimesh=m
    col.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    col.position=p+Vector3.UP*land.SampleActorHeight(p.x,p.z)
    col.visible=false
    smoke.append([col,material])
    add_child(col)

func step_mark(p,dir,surface,left):tracks.foot(p,dir,surface,left)
func gust(p,r,surface):tracks.burst(p,r,surface)
func tick(dt,focus,hero,streets,h,rain,snow):
    now+=dt
    tracks.tick(dt)
    ferry.update(dt,focus,streets,h)
    if street_visible!=streets or last_focus.distance_squared_to(focus)>1.:
        for s in stalls:s.visible=streets and focus.distance_squared_to(s.position)<62.*62.
        for s in smoke:s[0].visible=streets and focus.distance_squared_to(s[0].position)<61.*61.
        last_focus=focus
        street_visible=streets
    for s in smoke:
        if s[0].visible:s[1].set_shader_parameter("power",(.78 if h>5 and h<22 else .19)*(1.-.55*rain))
    birds.update(dt,focus,hero,streets and h>5.3 and h<18.75 and rain<.36 and snow<.24,get_parent())
