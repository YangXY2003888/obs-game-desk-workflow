"""Author an actual v3 Cubism binary with separate packed meshes and controls.
All positions are bound in the 1024 x 896 canvas with y pointing down.
Only operates on mesh geometry and metadata. The atlas layout is specified by parts.json.
"""
import sys,json,math,hashlib
from pathlib import Path
import numpy as np
sys.path.insert(0,str(Path(__file__).resolve().parents[1] / ".cache" / "rig" / "src"))
from autorig.build import RigBuilder,ArtMeshSpec
from autorig.mesh import Mesh
from moc3.io import Moc3
W,H=1024,896
ppu=512
root=Path(sys.argv[1]).resolve()
out=root/'model'
out.mkdir(exist_ok=True, parents=True)
layers=json.loads((root/'parts.json').read_text('utf-8'))
b=RigBuilder(W,H)
b.canvas.pixels_per_unit=ppu
b.canvas.canvas_flag=0
P={}
D=[]
def param(short,name,keys=(0,1),default=0,group='Game'):
    full='Param'+short
    P[short]=b.add_param(full,min(keys),max(keys),default,list(keys))
    D.append({'Id':full,'GroupId':'Group'+group,'Name':name})
for a,n in [('X','左右转头'),('Y','抬头低头'),('Z','歪头')]:
    param('Angle'+a,n,[-30,0,30],group='Head')
for side,name in [('L','左'),('R','右')]:
    param('Eye'+side+'Open',name+'眼开合',[0,.18,.48,1],1,'Head')
    param('Brow'+side+'Y',name+'眉高低',[-1,0,1],0,'Head')
param('MouthOpenY','张嘴',[0,.18,1],group='Head')
param('Breath','呼吸',group='Body')
param('HairSwing','发梢摆动',[-1,0,1],group='Body')
param('BodyAngleX','侧身',[-10,0,10],group='Body')
param('Device','设备 0 键鼠 1 Xbox 2 PS 3 读书',[0,1,2,3])
param('KeyboardX','键盘手左右',[-1,0,1],group='Desk')
param('KeyboardY','键盘手前后',[-1,0,1],group='Desk')
param('KeyPress','击键',group='Desk')
param('MouseX','鼠标左右',[-1,0,1],group='Desk')
param('MouseY','鼠标前后',[-1,0,1],group='Desk')
param('Click','点击',group='Desk')
param('PadSlide','平移手柄',[-1,0,1],group='Game')
param('Feedback','按键显示',[0,1],1,group='Game')
param('PadLift','抬起手柄',group='Game')
for side,sn in [('L','左'),('R','右')]:
    for axis,an in [('X','左右'),('Y','上下')]:
        param('Stick'+side+axis,sn+'摇杆'+an,[-1,0,1])
    param('Grip'+side,sn+'手按下')
cn={'BumperL':'左肩键','BumperR':'右肩键','TriggerL':'左扳机','TriggerR':'右扳机',
    'StickL':'按左摇杆','StickR':'按右摇杆','Menu':'菜单','Back':'返回',
    'MouseL':'鼠标左键','MouseR':'鼠标右键','MouseM':'鼠标中键',
    'PadA':'A / ×','PadB':'B / ○','PadX':'X / □','PadY':'Y / △',
    'DUp':'方向上','DDown':'方向下','DLeft':'方向左','DRight':'方向右'}
for l in layers:
    if (k:=l.get('act')) and k not in P:
        param(k,cn.get(k,'键位 '+k.removeprefix('Key')),group='Desk' if l['part']=='Keyboard' else 'Game')
parts={}
for l in layers:
    if l['part'] not in parts: parts[l['part']]=b.add_part('Part'+l['part'])
def anchors(l):
    t=l.get('type','')
    a=[]
    if 'device' in l:a.append('Device')
    if l['part']=='Head':
        a+=['AngleX','AngleY','AngleZ','Breath','BodyAngleX']
        if t in ('fringe','back'): a+=['HairSwing']
        if t.startswith(('eye','lid')):a+=['Eye'+t[-1]+'Open']
        if t.startswith('brow'):a+=['Brow'+t[-1]+'Y']
        if t.startswith('mouth'):a+=['MouthOpenY']
    elif t=='dress': a+=['Breath','BodyAngleX']
    elif t.startswith('upper'):
        a+=['Device','BodyAngleX','Breath']
    elif t.startswith(('lower','hand')):
        a+=['MouseX','MouseY','Click'] if t.endswith('L') else ['KeyboardX','KeyboardY','KeyPress']
        if t.startswith('lower'):a+=['BodyAngleX','Breath']
    elif t.startswith(('hold','page')):
        a+=['PadSlide','PadLift','Grip'+t[-1]]
        if t.startswith('hold'):a+=['BodyAngleX','Breath']
    elif t=='mouse': a+=['MouseX','MouseY']
    elif t in ('pad','book'):a+=['PadSlide','PadLift']
    elif t.startswith('stick'): a+=['Stick'+t[-1]+'X','Stick'+t[-1]+'Y']
    if l['part'].endswith('Display'): a+=['Feedback']
    if k:=l.get('act'):a+=[k]
    return a
def rotate(x,y,cx,cy,rad):
    cs,sn=math.cos(rad),math.sin(rad)
    return cx+cs*(x-cx)-sn*(y-cy),cy+sn*(x-cx)+cs*(y-cy)
def warp(l,u,v,p):
    x,y=l['x']+u*l['w'],l['y']+v*l['h']
    tx,ty=p.get('AngleX',0)/30,p.get('AngleY',0)/30
    t=l.get('type','')
    a=p.get('Breath',0); body=p.get('BodyAngleX',0)/10
    if l['part']=='Head':
        if t.startswith('eye'):
            f=p['Eye'+t[-1]+'Open']
            base=364-7*f
            y=base+(y-base)*(.052+.948*f)
            x+=(.5-u)*10*(1-f)
        if t.startswith('lid'):
            f=p['Eye'+t[-1]+'Open']
            y-=83*f
        if t.startswith('brow'):
            y-=p['Brow'+t[-1]+'Y']*12
        if t.startswith('mouth'):
            m=p['MouthOpenY']
            if t=='mouthopen':
                y=475+(y-475)*(.3+1.15*m)
                x=514+(x-514)*(.72+.31*m)
        # Art-mesh depth follows the cheek surface, with a slower back layer.
        depth={'back':.08,'fringe':.66,'face':.68}.get(t,1)
        width=(x-515)/255
        mid=(y-307)/255
        z=depth*(1-.37*width**2-.28*mid**2)
        if t=='fringe':
            z*=.58+.42*np.minimum(1,v*1.85)
            sway=(p['HairSwing']*15)*v**2
            x+=sway*(.4+.6*np.abs(width))
        elif t=='back': x+=p['HairSwing']*11*v**2
        x+=tx*(z*41+4)-tx**2*width*depth*7.5
        y-=ty*(z*34+3)+ty**2*mid*depth*6
        y+=ty*width**2*depth*10
        x,y=rotate(x,y,512,466,p['AngleZ']*math.pi/180*.38)
        x+=body*13
        y-=7*a
    if t=='dress':
        x+=14*body*(1-v)+(x-512)*.019*a*(1-v)
        y-=10*a*(1-v)
    if t.startswith(('upper','lower','hold','page','hand')):
        left=t.endswith('L')
        sign=-1 if left else 1
        dev=p.get('Device',0)
        sx,sy=512+sign*168+body*13,582-a*7
        ex,ey=512+sign*(193 if dev==0 else 255)+body*5,(640 if dev==0 else 663)-4*a
        if dev==0:
            if left:
                hx=253+42*p.get('MouseX',0)
                hy=704+17*p.get('MouseY',0)+10*p.get('Click',0)
            else:
                hx=723-105*p.get('KeyboardX',0)
                hy=711-36*p.get('KeyboardY',0)+22*p.get('KeyPress',0)
            wx,wy=hx,hy-14
        else:
            squeeze=p.get('Grip'+t[-1],0)
            hx=512+sign*(168 if dev==3 else 175)+p.get('PadSlide',0)*9-sign*squeeze*7
            hy=(706 if dev==3 else 694)-p.get('PadLift',0)*15-squeeze*8
            wx,wy=hx+sign*16,hy+1
        if t.startswith(('page','hand')):
            x=hx+(u-.5)*l['w']
            y=hy+(v-.5)*l['h']
            if t.startswith('hand'):
                y+=sign*4*(u-.5)
            else:
                x,y=rotate(x,y,hx,hy,-sign*.13)
        else:
            if t.startswith('upper'):
                ax,ay,bx,by,span,tail,width=sx,sy,ex,ey,42,26,116
            else:
                ax,ay,bx,by,span,tail,width=ex,ey,wx,wy,31,10,77
            dx,dy=bx-ax,by-ay
            length=max(.01,math.hypot(dx,dy))
            along=(v*(length+span+tail)-span)/length
            side=(u-.5)*width/length
            x=ax+along*dx+dy*side
            y=ay+along*dy-dx*side
    if t=='mouse':
        x+=42*p['MouseX'];y+=17*p['MouseY']
    if t in ('pad','book'):
        x+=p['PadSlide']*9;y-=15*p['PadLift']
    if t.startswith('stick'):
        x+=15*p['Stick'+t[-1]+'X'];y+=15*p['Stick'+t[-1]+'Y']
    if t=='keyboard':
        x=614+(x-614)*(.852+.26*v)
    return np.column_stack([(x-W*.5)/ppu,(y-H*.5)/ppu]).astype(np.float32)
def opacity(l,v):
    if 'device' in l and v['Device'] not in l['device']:return 0.
    t=l.get('type','')
    if t.startswith('lid'):return float(v['Eye'+t[-1]+'Open']<.48)
    if t.startswith('eye'):return float(v['Eye'+t[-1]+'Open']>0)
    if l['id']=='MouthRest':return float(v['MouthOpenY']<.18)
    if l['id']=='MouthOpen':return float(v['MouthOpenY']>=.18)
    return float(v.get(l.get('act'),1.))*v.get('Feedback',1.)
def setup(l,index):
    nx,ny=l.get('grid',[1,1])
    u,v=np.meshgrid(np.linspace(0,1,nx+1),np.linspace(0,1,ny+1))
    u,v=u.ravel(),v.ravel()
    ix=[]
    for j in range(ny):
        for i in range(nx):
            a=j*(nx+1)+i
            ix.extend((a,a+nx+1,a+1,a+1,a+nx+1,a+nx+2))
    x,y,w,h=l['uv']
    uv=np.column_stack([x+w*u,y+h*v]).astype(np.float32)/2048
    ids=anchors(l)
    pi=[P[k] for k in ids]
    state={k:b.params[P[k]].default for k in ids}
    mesh=Mesh(warp(l,u,v,state),uv,np.array(ix,dtype=np.uint16))
    def at(cell):
        params={k:b.params[i].keys[ci] for k,i,ci in zip(ids,pi,cell)}
        alpha.append(opacity(l,params))
        return warp(l,u,v,params)
    b.add_mesh(ArtMeshSpec('ArtMesh'+l['id'],mesh,parts[l['part']],draw_order=400+index,bound_params=pi,deform=at))
alpha=[]
for i,l in enumerate(layers): setup(l,i)
mod=b.build()
assert len(alpha)==len(mod['art_mesh_key_src.opacity'])
mod['art_mesh_key_src.opacity']=alpha
mod['art_mesh_src.drawable_flag']=[4]*len(layers)
for j in range(len(layers)):
    assert mod['art_mesh_src.key_len'][j]>0
bts=mod.to_bytes()
assert Moc3.from_bytes(bts).to_bytes()==bts
(out/'Avatar.moc3').write_bytes(bts)
def jsonout(path,data):Path(path).write_bytes(json.dumps(data,ensure_ascii=False,indent=2).encode('utf-8'))
jsonout(out/'Avatar.cdi3.json',{'Version':3,'Parameters':D,
 'ParameterGroups':[{'Id':'Group'+k,'GroupId':'','Name':name} for k,name in [('Head','表情与视线'),('Body','头发与身体'),('Desk','键盘与鼠标'),('Game','手柄与切换')]],
 'Parts':[{'Id':'Part'+s,'Name':s} for s in parts]})
expr=[]
for i,lab in enumerate(['Keyboard','Xbox','PlayStation','Book']):
    expr.append({'Name':lab,'File':lab+'.exp3.json'})
    jsonout(out/expr[-1]['File'],{'Type':'Live2D Expression','FadeInTime':0,'FadeOutTime':0,'Parameters':[{'Id':'ParamDevice','Value':i,'Blend':'Overwrite'}]})
refs={'Moc':'Avatar.moc3','Textures':['Avatar.2048.png'],'DisplayInfo':'Avatar.cdi3.json','Expressions':expr}
def idle():
    rows={'ParamAngleX':[0,-3,-1,3,0],'ParamAngleY':[0,-7,-5,2,0],'ParamAngleZ':[0,3,1,-2,0],'ParamHairSwing':[0,.22,-.15,-.2,0],'ParamBreath':[0,1,0,1,0]}
    curves=[]
    for id,vals in rows.items():
        seg=[0,vals[0]]
        for j,x in enumerate(vals[1:]):
            seg.extend([1,2*j+.67,vals[j],2*j+1.33,x,2*j+2,x])
        curves.append({'Target':'Parameter','Id':id,'Segments':seg})
    meta={'Duration':8,'Fps':30,'Loop':True,'AreBeziersRestricted':False,'CurveCount':len(curves),'TotalSegmentCount':4*len(curves),'TotalPointCount':13*len(curves),'UserDataCount':0,'TotalUserDataSize':0}
    jsonout(out/'Idle.motion3.json',{'Version':3,'Meta':meta,'Curves':curves,'UserData':[]})
idle()
refs['Motions']={'Idle':[{'File':'Idle.motion3.json','FadeInTime':.4,'FadeOutTime':.4}]}
jsonout(out/'Avatar.model3.json',{'Version':3,'FileReferences':refs,'Groups':[{'Target':'Parameter','Name':'EyeBlink','Ids':['ParamEyeLOpen','ParamEyeROpen']},{'Target':'Parameter','Name':'LipSync','Ids':['ParamMouthOpenY']}],'HitAreas':[{'Id':'ArtMeshFace','Name':'Head'}]})
print(dict(length=len(bts),meshes=len(layers),keyframes=len(alpha),parameter_count=len(P),sha256=hashlib.sha256(bts).hexdigest()))
