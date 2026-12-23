extends Node3D
# A shallow-draft sampan alongside the flooded approach to Ngũ Độc.
# Set before adding to the tree.
var berth=Vector3(330.6,-3.4,144.1)
var heading=-.25
var hull=Node3D.new()
var lamp=Node3D.new()
var light=OmniLight3D.new()
var lantern=StandardMaterial3D.new()
var rings=[]
var clock=0.

func plank(parent,at,dimensions,material):
    var shape=BoxMesh.new()
    shape.size=dimensions
    return piece(parent,shape,at,material)

func piece(parent,shape,at,material):
    var item=MeshInstance3D.new()
    shape.material=material
    item.mesh=shape
    item.position=at
    parent.add_child(item)
    return item

func finish(hex):
    var m=StandardMaterial3D.new()
    m.albedo_color=Color(hex)
    m.roughness=.77
    return m

func _ready():
    visible=false
    position=berth
    rotation.y=heading
    add_child(hull)
    var oak=finish("542e22")
    var bamboo=finish("ad7042")
    var rope=finish("d5a15b")
    var cover=finish("245155")
    for j in range(-10,11):
        var u=j/10.
        var w=.92-.67*pow(abs(u),2.7)
        var y=.16+.37*pow(abs(u),3.)
        var x=j*.295
        var yaw=.56*sign(u)*pow(abs(u),1.7)
        var pitch=.35*sign(u)*u*u
        plank(hull,Vector3(x,y-.225,0),Vector3(.335,.43,2*w),oak).rotation.z=pitch
        plank(hull,Vector3(x,y,0),Vector3(.285,.043,2*w-.01),bamboo).rotation.z=pitch
        for side in [-1,1]:
            plank(hull,Vector3(x,y+.085,w*side),Vector3(.374,.285,.083),oak).rotation=Vector3(.14*side,yaw*side,pitch)
            plank(hull,Vector3(x,y+.24,w*side),Vector3(.373,.04,.107),rope).rotation=Vector3(0,yaw*side,pitch)
    # Arched woven awning with exposed ribs.
    for j in range(-6,7):
        var angle=j*PI/13.
        var p=Vector3(-.63,.67+.92*cos(angle),.92*sin(angle))
        plank(hull,p,Vector3(2.48,.07,.23),cover).rotation.x=-angle
        for dx in [-1.16,0.,1.16]:
            plank(hull,p+Vector3(dx,.03*cos(angle),.03*sin(angle)),Vector3(.069,.086,.234),bamboo).rotation.x=-angle
    for side in [-1,1]:
        plank(hull,Vector3(-.63,.54,side*.895),Vector3(2.45,.38,.055),cover)
        for dx in [-1.16,0.,1.16]:
            plank(hull,Vector3(-.63+dx,.54,side*.92),Vector3(.06,.5,.06),bamboo)
    plank(hull,Vector3(2.37,1.32,-.14),Vector3(.069,2.22,.069),oak)
    plank(hull,Vector3(2.65,2.36,-.14),Vector3(.79,.075,.065),bamboo)
    # The planks move as one. Batch by finish to avoid a draw call per board.
    var groups={}
    for board in hull.get_children():
        var mat=board.mesh.material
        if not groups.has(mat):groups[mat]=[]
        groups[mat].append(board.transform.scaled_local(board.mesh.size))
        board.free()
    for mat in groups:
        var batch=MultiMesh.new()
        batch.transform_format=MultiMesh.TRANSFORM_3D
        var cube=BoxMesh.new()
        cube.material=mat
        batch.mesh=cube
        batch.instance_count=groups[mat].size()
        for k in range(batch.instance_count):batch.set_instance_transform(k,groups[mat][k])
        var group=MultiMeshInstance3D.new()
        group.multimesh=batch
        hull.add_child(group)
    hull.add_child(lamp)
    lamp.position=Vector3(2.91,2.34,-.14)
    plank(lamp,Vector3(0,-.12,0),Vector3(.017,.24,.017),oak)
    lantern.albedo_color=Color("c32610")
    lantern.emission_enabled=true
    lantern.emission=Color("ff5512")
    var orb=SphereMesh.new()
    orb.radius=.232
    orb.height=.56
    piece(lamp,orb,Vector3(0,-.45,0),lantern)
    for y in [-.20,-.70]:
        var cap=CylinderMesh.new()
        cap.height=.07
        cap.top_radius=.135
        cap.bottom_radius=.135
        piece(lamp,cap,Vector3(0,y,0),rope)
    plank(lamp,Vector3(0,-.82,0),Vector3(.037,.24,.037),rope)
    lamp.add_child(light)
    light.light_color=Color("ffad50")
    light.omni_range=4.
    light.position=Vector3(0,-.52,.12)
    for i in range(3):
        var m=ShaderMaterial.new()
        m.shader=preload("res://Presentation/Wildlife/waves.gdshader")
        var plane=PlaneMesh.new()
        plane.size=Vector2(7.8,3.6)
        var ring=piece(self,plane,Vector3(0,.055,0),m)
        ring.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        rings.append(m)

func update(dt,focus,streets,h):
    visible=streets and position.distance_squared_to(focus)<2800.
    if not visible:
        if hull.process_mode!=Node.PROCESS_MODE_DISABLED:hull.process_mode=Node.PROCESS_MODE_DISABLED
        return
    if hull.process_mode==Node.PROCESS_MODE_DISABLED:hull.process_mode=Node.PROCESS_MODE_INHERIT
    clock+=dt
    hull.position.y=.045*sin(clock*2.3)
    hull.rotation.x=.042*sin(clock*1.93)
    hull.rotation.z=.022*sin(clock*1.37)
    lamp.rotation.z=.092*sin(clock*2.6)
    var night=1.-smoothstep(5.,7.,h)+smoothstep(17.,19.,h)
    lantern.emission_energy_multiplier=.14+night*(2.+.09*sin(clock*6.))
    light.light_energy=night*1.36
    for i in range(3):
        rings[i].set_shader_parameter("age",fmod(clock*.32+i/3.,1.))

