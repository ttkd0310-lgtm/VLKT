extends Node3D
var slots=[]
var cursors=[0,0,0]
var rng=RandomNumberGenerator.new()
var elapsed=0.

func _ready():
    rng.seed=50433
    var quad=PlaneMesh.new()
    quad.size=Vector2.ONE
    var m=ShaderMaterial.new()
    m.shader=preload("res://Presentation/Living/trace.gdshader")
    quad.material=m
    var leaf=SphereMesh.new()
    leaf.rings=3
    leaf.radial_segments=6
    var mat=StandardMaterial3D.new()
    mat.albedo_color=Color("d29135")
    mat.roughness=.98
    leaf.material=mat
    for i in range(96):
        var n=MeshInstance3D.new()
        n.mesh=quad if i<72 else leaf
        n.visible=false
        n.cast_shadow=GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
        add_child(n)
        slots.append({"n":n,"born":-10.})

func emit_at(pos,vel,span,diameter,color,kind,angle=0.):
    # Give long-lived footprints their own slots, even during multiple impacts.
    var pool=0 if kind<0 else (1 if kind<2 else 2)
    var first=[0,32,72][pool]
    var k=first+cursors[pool]
    cursors[pool]=(cursors[pool]+1)%[32,40,24][pool]
    var s=slots[k]
    s.born=elapsed
    s.pos=pos
    s.vel=vel
    s.span=span
    s.diameter=diameter
    s.color=color
    s.kind=kind
    var n=s.n
    n.position=pos
    n.rotation=Vector3(0,angle,0)
    n.visible=false
    if kind<2:n.set_instance_shader_parameter("ring",float(kind))

func foot(p,dir,surface,left):
    var yaw=atan2(-dir.x,-dir.z)
    if surface=="snow" or surface=="earth" or surface=="wet":
        var tint=Color(.07,.105,.17,.50) if surface=="snow" else Color(.035,.019,.012,.33)
        emit_at(p,Vector3.ZERO,5.4 if surface=="snow" else 2.4,.36,tint,-1,yaw+(.09 if left else -.09))
    if surface=="wet":
        emit_at(p+Vector3.UP*.01,Vector3.ZERO,.48,.83,Color(.66,.81,.94,.58),1)
    elif surface=="stone" or surface=="wood":return
    for i in range(4):
        var d=Vector3(rng.randf_range(-.7,.7),rng.randf_range(.42,1.),rng.randf_range(-.7,.7))-dir*.64
        var c=Color(.53,.38,.225,.32)
        if surface=="snow" or surface=="wet":c=Color(.73,.82,.92,.49)
        if surface=="grass":c=Color(.24,.33,.08,.36)
        emit_at(p,d,rng.randf_range(.31,.55),.14 if surface=="wet" else .41,c,0)

func burst(p,r,surface):
    var wet=surface=="wet"
    if wet:emit_at(p+Vector3.UP*.065,Vector3.ZERO,.66,r*1.65,Color(.75,.92,1.,.48),1)
    for i in range(12):
        var a=TAU*i/12.+rng.randf_range(-.15,.15)
        var d=Vector3(cos(a),rng.randf_range(.43,1.1),sin(a))
        var c=Color(.79,.86,.93,.45) if surface=="snow" or wet else Color(.67,.45,.19,.31)
        emit_at(p+d*.31,d*r*.87,rng.randf_range(.45,.79),.65,c,0)
        if not wet and surface!="snow":
            emit_at(p+d*.48,d*r,1.03,.205,c,2,a)

func tick(dt):
    elapsed+=dt
    for s in slots:
        if s.born<0:continue
        var n=s.n
        var t=elapsed-s.born
        var u=t/s.span
        if u>=1.:
            n.visible=false
            s.born=-10.
            continue
        n.visible=true
        var size=s.diameter
        if s.kind==2:
            n.position=s.pos+s.vel*t*(1.-u*.54)+Vector3.UP*(.48*sin(PI*u)-.5*t*t)
            n.rotation.x+=dt*10.
            n.rotation.z+=dt*7.
            n.scale=Vector3(.47,.12,1.)*size*(1.-u)
        else:
            if s.kind==0:
                n.position=s.pos+s.vel*t*(1.-.35*u)
                n.rotation.x=.55
                size*=.35+u
            if s.kind==1:size*=.27+u
            n.scale=Vector3(size*(.53 if s.kind<0 else 1.),1.,size)
            var c=s.color
            c.a*=1.-smoothstep(.43,1.,u) if s.kind<0 else (1.-u)
            n.set_instance_shader_parameter("tint",Vector4(c.r,c.g,c.b,c.a))

