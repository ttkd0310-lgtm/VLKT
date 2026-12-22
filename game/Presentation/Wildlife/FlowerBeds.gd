extends RefCounted
# Only track existing map flowers from currently streamed chunks.
const BLOOMS = ["D04X","D04Y","D04Z","D050","D051","D052"]
const LIMIT = 4
var beds = {}
var pairs = []
var next_check = 0.

func setup(life):
    for i in range(LIMIT):
        var pair = Node3D.new()
        pair.visible = false
        life.add_child(pair)
        var targets = []
        life.pollinator(Vector3.ZERO,targets,i,1.37*i+.11,pair)
        life.pollinator(Vector3.ZERO,targets,4,1.37*i+1.2,pair)
        pairs.append([pair,targets])

func add_chunk(chunk,zones):
    var points = []
    for node in chunk.get_children():
        if not node is MultiMeshInstance3D or str(node.name).get_slice("_",1) not in BLOOMS:
            continue
        # A chunk can enter the tree before its flower children do.
        var placement = chunk.global_transform * node.transform
        var multi = node.multimesh
        var box = multi.mesh.get_aabb()
        var tip = box.get_center() + Vector3.UP*box.size.y*.39
        for i in range(multi.instance_count):
            var point = placement * multi.get_instance_transform(i) * tip
            if not points.any(func(p):return p.distance_squared_to(point)<.18):
                points.append(point)
    var result = []
    for point in points:
        if zones.any(func(z):return z[1].distance_squared_to(point)<49.):continue
        if result.any(func(group):return group[0].distance_squared_to(point)<81.):continue
        var group = points.filter(func(p):return p.distance_squared_to(point)<12.25 and abs(p.y-point.y)<.65)
        if group.size()>=3:
            result.append(group.slice(0,6))
    if not result.is_empty():
        beds[chunk]=result
        next_check=0.

func remove_chunk(chunk):
    if beds.erase(chunk):
        next_check=0.

func update(dt,focus):
    next_check-=dt
    if next_check>0.:return
    next_check=.24
    var nearby=[]
    for groups in beds.values():
        for group in groups:
            if group[0].distance_squared_to(focus)<32.*32.:
                nearby.append(group)
    nearby.sort_custom(func(a,b):return a[0].distance_squared_to(focus)<b[0].distance_squared_to(focus))
    if nearby.size()>LIMIT:nearby.resize(LIMIT)
    # Keep a pair attached to the same bed as the camera moves past other beds.
    for slot in pairs:
        if slot[0].visible and slot[1] in nearby:
            nearby.erase(slot[1])
        else:
            slot[0].visible=false
    for slot in pairs:
        if nearby.is_empty():break
        if slot[0].visible:continue
        slot[1].assign(nearby.pop_front())
        slot[0].visible=true

