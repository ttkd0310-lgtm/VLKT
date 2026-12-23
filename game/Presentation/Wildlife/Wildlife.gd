extends Node3D
# Decorative, no collision or gameplay state. WorldManager owns the terrain chunks.
const WIND=preload("res://Presentation/Wildlife/wind.gdshader")
const FISH=preload("res://Presentation/Wildlife/fish.gdshader")
const WAVES=preload("res://Presentation/Wildlife/waves.gdshader")
const PLANTS=["D04X","D04Y","D04Z","D050","D051","D052","D054","D055","D056","D057","D058","D059","D05A","D05B","D05C","D05D","D05E","D05F"]
const TREES=["D003","D004","D005","D006","D007","D008","D009","D00A","D00C","D00D","D00G","D00H","D00I","D00J","D00K","D00L","D00M","D067","D07V","D07W","D07Y","D08Y"]
var beds=preload("res://Presentation/Wildlife/FlowerBeds.gd").new()
var world
var clock=0.
var wind_speed=1.
var brushes=[]
var wave_life=0.
var hero_pos=Vector3.ONE*10000
var impulse=Vector3.ZERO
var extent=0.
var camera_rig: Node3D
var atmosphere: Node
var meshes={}
var wings=[]
var flies=[]
var fish=[]
var flowers=[]
var rings=[]
var lilies=[]
var winds=[]
var vegetation = {}
var next_check=0.
var zones=[]
var motion_dt=0.033
var leaves
var rng=RandomNumberGenerator.new()

# MainController builds the world and the camera in its own _Ready.
func _ready():
    set_process(false)
    var args = OS.get_cmdline_user_args()
    if DisplayServer.get_name() == "headless" or "host-dedicated" in args or "no-wildlife" in args:
        return
    await get_parent().ready
    atmosphere = get_parent().get_node("GraphicsUpgrade")
    camera_rig = get_parent().get_node("Wc3Camera")
    var manager = get_parent().get_node("WorldManager")
    var chunks = manager.get_node("TerrainChunks")
    if chunks.get_child_count() == 0:
        return
    setup(manager)
    beds.setup(self)
    chunks.child_exiting_tree.connect(beds.remove_chunk)
    chunks.child_entered_tree.connect(bind_chunk)
    for chunk in chunks.get_children():
        bind_chunk(chunk)
    process_priority = 10
    step(0.,camera_rig.global_position)
    set_process(true)
    print("[Wildlife] habitats=", zones.size(), " pool=", flies.size(), " koi=", fish.size(), " wind=", winds.size())

func _process(delta):
    step(delta,camera_rig.global_position)

func shape(id):
    if id in meshes:return meshes[id]
    var f=FileAccess.open("res://Presentation/Wildlife/"+id+".meshdata",FileAccess.READ)
    var n=f.get_32()
    var count=f.get_32()
    var pos=f.get_buffer(n*12).to_vector3_array()
    var norm=f.get_buffer(n*12).to_vector3_array()
    var rgb=f.get_buffer(n*12).to_vector3_array()
    var indices=f.get_buffer(count*4).to_int32_array()
    var colors=PackedColorArray()
    for v in rgb:colors.push_back(Color(v.x,v.y,v.z))
    var a=[]
    a.resize(Mesh.ARRAY_MAX)
    a[Mesh.ARRAY_VERTEX]=pos
    a[Mesh.ARRAY_NORMAL]=norm
    a[Mesh.ARRAY_COLOR]=colors
    a[Mesh.ARRAY_INDEX]=indices
    var mesh=ArrayMesh.new()
    mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES,a)
    var mat=StandardMaterial3D.new()
    mat.vertex_color_use_as_albedo=true
    mat.cull_mode=BaseMaterial3D.CULL_DISABLED
    mat.roughness=.8
    mat.metallic_specular=.16
    mat.backlight_enabled=true
    mat.backlight=Color(.14,.13,.12)
    mesh.surface_set_material(0,mat)
    meshes[id]=mesh
    return mesh

func obj(id,where,parent):
    var m=MeshInstance3D.new()
    m.mesh=shape(id)
    m.position=where
    parent.add_child(m)
    return m

func wingmesh(i):
    var path="res://Presentation/Wildlife/wing%d.png"%i
    var im=load(path).get_image() if ResourceLoader.exists(path) else Image.load_from_file(path)
    if im.is_compressed():im.decompress()
    im.generate_mipmaps()
    var mat=StandardMaterial3D.new()
    mat.albedo_texture=ImageTexture.create_from_image(im)
    mat.cull_mode=BaseMaterial3D.CULL_DISABLED
    mat.transparency=BaseMaterial3D.TRANSPARENCY_ALPHA_SCISSOR if i!=4 else BaseMaterial3D.TRANSPARENCY_ALPHA
    mat.alpha_scissor_threshold=.42
    mat.roughness=.85
    mat.backlight_enabled=true
    mat.backlight=Color(.03,.03,.03)
    mat.emission_enabled=true
    mat.emission_texture=mat.albedo_texture
    mat.emission=Color.WHITE
    mat.metallic_specular=.13
    mat.emission_energy_multiplier=.12
    var m=PlaneMesh.new()
    m.size=Vector2(.37,.36) if i!=4 else Vector2(.178,.13)
    m.center_offset=Vector3(m.size.x*.5,0,0)
    m.material=mat
    wings.append(m)

func pollinator(center,stops,kind,seedval,zone):
    var bee=kind==4
    var n=Node3D.new()
    zone.add_child(n)
    obj("bee" if bee else "butterfly",Vector3.ZERO,n)
    var ws=[]
    for sign_x in [-1,1]:
        var joint=Node3D.new()
        n.add_child(joint)
        joint.position=Vector3(sign_x*.012,.015,0)
        var w=MeshInstance3D.new()
        w.mesh=wings[kind]
        w.scale.x=sign_x
        joint.add_child(w)
        ws.append(joint)
    n.scale=Vector3.ONE*(.95+.16*sin(seedval*7.))
    var sh=shadow(zone,center,.27 if bee else .53,.17 if bee else .35,.35)
    flies.append({"size":n.scale.x,"shadow":sh,"node":n,"bee":bee,"phase":seedval,"w":ws,"base":center,"stops":stops,"zone":zone})

func patch(center,offsets,num,idx):
    var zone=Node3D.new()
    add_child(zone)
    zones.append([zone,center,0])
    var stops=[]
    for offset in offsets:
        var pos=center+Vector3(offset.x,0,offset.y)
        pos.y=world.SampleActorHeight(pos.x,pos.z)
        var m=obj("blossoms",pos,zone)
        var r=rng.randf_range(.94,1.29)
        m.scale=Vector3.ONE*r
        m.rotation.y=rng.randf_range(0.,TAU)
        shadow(zone,pos+Vector3.UP*.026,1.63,1.45,.48)
        flowers.append([m,pos.x*1.51+pos.z*2.,zone])
        stops.append(pos+Vector3(0,.59*r,0))
    for i in range(num):
        var points=stops.duplicate()
        for k in range(i%points.size()):points.push_back(points.pop_front())
        if i%2:points.reverse()
        pollinator(center,points,4 if i%3==2 or i==num-1 else ((idx+i)%4),i*1.37+idx*.18,zone)

func visit(f,t):
    var bee=f.bee
    var phase=f.phase
    var count=f.stops.size()
    var travel=t*(.455 if bee else .277)*(1.+.044*cos(phase*11.))+phase*.531
    var j=floori(travel)%count
    var pos=f.stops[j]
    var dst=f.stops[(j+1)%count]
    var u=clamp((fmod(travel,1.)-(.245 if bee else .115))/(.755 if bee else .885),0.,1.)
    var v=smoothstep(0.,1.,u)
    var vec=dst-pos
    var across=Vector3(-vec.z,0,vec.x).normalized()
    var arc=sin(v*PI)
    var side=sin(phase+float(j)*3.4)*(.43 if bee else 1.24)+.24*cos(v*TAU+phase)
    var rise=(.41 if bee else .89+.26*cos(phase*2.3))+(.12 if bee else .24)*sin(v*PI*3.+phase)
    var hover=Vector3(.05*sin(t*9.+phase),.07*cos(t*11.+phase),.08*sin(t*6.+phase))
    var target=pos.lerp(dst,v)+arc*(across*side+Vector3.UP*rise+hover)
    target.y+=.081 if bee else .055
    var forward=vec+across*side*PI*cos(v*PI)
    var n=f.node
    f.shadow.position=Vector3(target.x-.18*arc,lerp(pos.y,dst.y,v)-.528,target.z+.086*arc)
    n.position=target
    var goal=atan2(-forward.x,-forward.z)
    n.rotation.y=lerp_angle(n.rotation.y,goal,1.-exp(-8.5*motion_dt))
    n.rotation.z=arc*.3*cos(phase+v*TAU)
    n.rotation.x=-.27+arc*.41+.13*cos(PI*v)
    var freq=11.9 if bee else 4.24+.45*sin(phase)
    var beat=TAU*(t*freq+.16*sin(5.23*t+phase)+phase)
    var flap=.09+.72*sin(beat) if bee else lerp(1.13+.14*sin(3*t),.33+.93*sin(beat),smoothstep(0.,.56,arc))
    for k in [0,1]:
        f.w[k].rotation.z=flap*(1 if k else -1)
        f.w[k].rotation.y=.14*cos(beat)*(1 if k else -1)

func pond(center,along,width,radius,count):
    var zone=Node3D.new()
    add_child(zone)
    zones.append([zone,center,1])
    var across=Vector3(along.z,0,-along.x)
    for i in range(count):
        var n=obj("koi"+str(i%4),center,zone)
        var mat=ShaderMaterial.new()
        mat.shader=FISH
        n.material_override=mat
        n.extra_cull_margin=.35
        var size=.66+.22*sin(i*1.7+.6)
        n.scale=Vector3.ONE*size
        var sh=shadow(zone,center,.33,.87,.43)
        fish.append({"shadow":sh,"node":n,"mat":mat,"origin":center,"along":along,"across":across,"idx":i,
            "phase":TAU*i/count+.10*cos(7.*i),"rad":radius*(.87+.09*sin(i*4.5)),"wide":width*(.63+.34*cos(i*3.2)),"zone":zone})
    for s in [-1,1]:
        var pos=center+across*width*s*.93+along*radius*(.62 if s<0 else -.71)
        pos.y+=.032
        var lily=obj("lotus",pos,zone)
        lily.scale=Vector3.ONE*(.77 if s<0 else 1.)
        lily.rotation.y=s*1.8
        lilies.append([lily,pos,s*1.7+center.x,zone])
    for i in range(3):
        var ring=MeshInstance3D.new()
        zone.add_child(ring)
        var m=PlaneMesh.new()
        m.size=Vector2(1.25,1.25)
        var mat=ShaderMaterial.new()
        mat.shader=WAVES
        mat.render_priority=3
        m.material=mat
        ring.mesh=m
        ring.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        rings.append([ring,mat,center+across*width*.39*sin(float(i)*5.)+along*radius*(i-1)*.53+Vector3.UP*.026,i*2.11,zone])

func swim(f,t):
    var i=f.idx
    var phase=f.phase
    var u=.34*t+phase+.125*sin(t*1.17+phase*2.1)
    var r=f.rad
    var w=f.wide
    var x=r*sin(u)
    var y=w*cos(u)+.134*sin(3.*u+phase)
    var vel=f.along*r*cos(u)+f.across*(-w*sin(u)+.402*cos(3.*u+phase))
    var n=f.node
    var depth=.214+.041*sin(u*3.+phase)+.021*cos(i*4.4)
    n.position=f.origin+f.along*x+f.across*y-Vector3.UP*depth
    n.rotation.y=atan2(-vel.x,-vel.z)
    f.shadow.position=n.position+Vector3(-.086,depth-.51,.076)
    f.shadow.rotation.y=n.rotation.y
    n.rotation.z=.13*sin(u)
    n.rotation.x=-.048*cos(u*3.+phase)
    f.mat.set_shader_parameter("bend",8.7*t+phase+.87*sin(t*2.43+phase))
    f.mat.set_shader_parameter("turn",-cos(u))
    f.mat.set_shader_parameter("power",.67+.18*sin(t*2.43+phase)+.17*abs(cos(u)))

# Original-map point -> current world layout (same point on the original map).
func here(p):
    var at=world.MapPointFlat(Vector2(p.x,p.z))
    return Vector3(at.x,p.y,at.y)

func setup(w):
    world=w
    rng.seed=98107
    for i in range(5):wingmesh(i)
    patch(here(Vector3(-372.2,-2.5,296.8)),[Vector2(-1.31,.23),Vector2(-.78,-.72),Vector2(.06,.45),Vector2(1.07,-.28),Vector2(1.73,.45)],6,0)
    patch(here(Vector3(-379.8,-2.5,293.9)),[Vector2(-1.25,-.52),Vector2(-.35,.43),Vector2(.87,-.23)],4,2)
    patch(here(Vector3(-368.7,-2.5,302.5)),[Vector2(-.93,-.23),Vector2(-.14,.47),Vector2(.23,-.66),Vector2(.94,.08)],5,1)
    patch(here(Vector3(-344.3,-2.5,304.3)),[Vector2(-1.3,.12),Vector2(-.26,.51),Vector2(.92,-.43),Vector2(1.1,.72)],5,3)
    patch(here(Vector3(-273.46,-2.50,341.84)),[Vector2(-.47,-.94),Vector2(.23,-.08),Vector2(.95,.82),Vector2(1.62,-.16)],5,0)
    pond(here(Vector3(-277.87,-3.4,338.5)),Vector3.BACK,1.21,3.18,8)
    pond(here(Vector3(-278.19,-3.4,350.25)),Vector3.BACK,1.43,3.30,7)
    pond(here(Vector3(-376.75,-3.4,285.75)),Vector3.RIGHT,1.35,4.62,8)
    falling()

# One wind material per shared mesh surface, regardless of how often chunks reload.
func bind_chunk(chunk):
    beds.add_chunk(chunk,zones)
    for n in chunk.get_children():
        if not n is MultiMeshInstance3D or not str(n.name).begins_with("Doodad_"):continue
        var id=str(n.name).get_slice("_",1)
        if id not in TREES and id not in PLANTS:continue
        var mesh=n.multimesh.mesh
        if mesh in vegetation:continue
        vegetation[mesh]=true
        var bounds=mesh.get_aabb()
        for j in range(mesh.get_surface_count()):
            var old=mesh.surface_get_material(j)
            if not old is StandardMaterial3D or not old.albedo_texture:continue
            if old.blend_mode!=BaseMaterial3D.BLEND_MODE_MIX:continue
            var mat=ShaderMaterial.new()
            mat.shader=WIND
            var amount=1.18 if id in ["D00H","D067"] else (.83 if id in TREES else 1.73)
            mat.set_shader_parameter("anchor",bounds.position.y)
            mat.set_shader_parameter("extent",bounds.size.y)
            mat.set_shader_parameter("breeze",wind_speed*amount)
            var entry={"mesh":mesh,"surface":j,"wind":mat,"source":null,"texture":null,"normal":null}
            if id in PLANTS:
                mat.set_shader_parameter("soft",true)
                mat.set_shader_parameter("hero",hero_pos)
                brushes.append(mat)
            winds.append(entry)
            sync_surface(entry)

# WorldManager can change materials when switching detail and upload HD textures later.
func sync_surface(e):
    var active=e.mesh.surface_get_material(e.surface)
    if active!=e.wind:
        if not active is StandardMaterial3D or not active.albedo_texture:return
        e.source=active
        e.wind.set_shader_parameter("cut",.38 if active.transparency!=0 else 0.)
        e.wind.set_shader_parameter("flutter",.19 if active.transparency==0 else 1.)
        e.mesh.surface_set_material(e.surface,e.wind)
    var albedo=e.source.albedo_texture
    if e.texture!=albedo:
        e.texture=albedo
        e.wind.set_shader_parameter("tex",albedo)
    var normal=e.source.normal_texture if e.source.normal_enabled else null
    if e.normal!=normal:
        e.normal=normal
        e.wind.set_shader_parameter("has_relief",normal!=null)
        e.wind.set_shader_parameter("relief",normal)

func brush(where):
    hero_pos=where
    for m in brushes:m.set_shader_parameter("hero",where)

func push_plants(where,radius):
    impulse=where
    extent=radius
    wave_life=.72
    for m in brushes:m.set_shader_parameter("pulse",Vector4(where.x,where.y,where.z,radius))

func step(delta,focus):
    if wave_life>0:
        wave_life=max(0.,wave_life-delta)
        for m in brushes:m.set_shader_parameter("age",1.-wave_life/.72)
    motion_dt=delta
    clock+=delta
    leaves.set_shader_parameter("current",clock)
    leaves.set_shader_parameter("wind",wind_speed)
    next_check-=delta
    if next_check<=0:
        for e in winds:sync_surface(e)
        next_check=.46
    # Keep the far edge of the play area populated when zooming out.
    var radius=max(32.,camera_rig.Distance*1.35)
    for z in zones:
        var show_zone=z[1].distance_squared_to(focus)<radius*radius
        if z[0].visible!=show_zone:z[0].visible=show_zone
    beds.update(delta,focus)
    var activity = atmosphere.PollinatorActivity
    for f in flies:
        if not f.zone.visible:continue
        var flying = activity > .01
        if f.node.visible != flying:
            f.node.visible = flying
            f.shadow.visible = flying
        if not flying:continue
        var size = activity * f.size
        if not is_equal_approx(f.node.scale.x,size):f.node.scale = Vector3.ONE*size
        visit(f,clock)
    for f in flowers:
        if not f[2].visible:continue
        var diff=f[0].position-hero_pos
        var tilt=diff.normalized()*.56*(1.-smoothstep(.15,1.27,diff.length()))
        if wave_life>0:
            var ray=f[0].position-impulse
            tilt+=ray.normalized()*wave_life*(1.-smoothstep(0.,1.1,abs(ray.length()-extent*(1.-wave_life/.72))))
        f[0].rotation.z=wind_speed*.071*(sin(2.28*clock+f[1])+.65*sin(clock*3.3+f[1]*.38))-tilt.x
        f[0].rotation.x=tilt.z
    for f in fish:
        if f.zone.visible:swim(f,clock)
    for a in lilies:
        if not a[3].visible:continue
        var pulse=clock*1.85+a[2]
        a[0].position=a[1]+Vector3(.025*cos(pulse*.67),.008*sin(pulse),.02*sin(pulse*.82))
        a[0].rotation.z=.021*cos(pulse)
        a[0].rotation.x=.018*sin(pulse*.8)
    for r in rings:
        if not r[4].visible:continue
        var age=fmod(clock+r[3],5.73)
        r[0].position=r[2]
        r[0].visible=age<1.65
        r[1].set_shader_parameter("age",age/1.65)

func shadow(parent,point,w,h,alpha):
    var n=MeshInstance3D.new()
    n.position=point
    var plane=PlaneMesh.new()
    plane.size=Vector2(w,h)
    var mat=ShaderMaterial.new()
    mat.shader=preload("res://Presentation/Wildlife/shade.gdshader")
    mat.set_shader_parameter("density",alpha)
    plane.material=mat
    n.mesh=plane
    n.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    parent.add_child(n)
    return n

func falling():
    var m=MultiMesh.new()
    m.transform_format=MultiMesh.TRANSFORM_3D
    m.use_colors=true
    m.use_custom_data=true
    var shape_leaf=PlaneMesh.new()
    shape_leaf.size=Vector2(.235,.153)
    leaves=ShaderMaterial.new()
    leaves.shader=preload("res://Presentation/Wildlife/petals.gdshader")
    shape_leaf.material=leaves
    m.mesh=shape_leaf
    m.instance_count=54
    for i in range(m.instance_count):
        var x=rng.randf_range(-4.7,4.4)
        var z=rng.randf_range(-4.2,4.1)
        var h=rng.randf_range(5.1,9.8)
        m.set_instance_transform(i,Transform3D(Basis(),Vector3(x,h,z)))
        m.set_instance_custom_data(i,Color(rng.randf(),h,rng.randf(),1.))
        m.set_instance_color(i,Color(1.,rng.randf_range(.054,.34),.026))
    var node=MultiMeshInstance3D.new()
    node.multimesh=m
    node.extra_cull_margin=11.
    node.position=here(Vector3(-324.3,-1.82,320.3))
    node.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
    add_child(node)
