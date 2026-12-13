import numpy as np
from PIL import Image, ImageFilter
S='/mnt/user-data/uploads/Mukyoung/_inbox/ph2k/'
def srgb(c): return np.array(c,dtype=np.float32)
# (출력이름, 원본, 어두운색, 밝은색, 대비k, 중간 강조색(선택), 노멀세기)
L=[('t_grass','grass_ground',(0.22,0.35,0.15),(0.50,0.64,0.32),0.7,None,0.5),
   ('t_meadow','grass_ground',(0.34,0.38,0.17),(0.66,0.67,0.38),0.6,None,0.45),
   ('t_sand','coast_sand_01',(0.70,0.62,0.46),(0.95,0.89,0.73),0.55,None,0.5),
   ('t_rock','dry_riverbed_rock',(0.28,0.28,0.33),(0.70,0.69,0.68),0.9,None,0.8),
   ('t_dirt','gravel_road',(0.42,0.32,0.22),(0.72,0.60,0.44),0.7,None,0.5),
   ('t_pave','patterned_concrete_pavers',(0.42,0.42,0.43),(0.80,0.79,0.76),0.9,None,0.7),
   ('t_rock2','cliff_side',(0.22,0.23,0.27),(0.60,0.60,0.61),0.95,None,0.8),
   ('t_erosion','rock_face',(0.10,0.04,0.07),(0.48,0.16,0.20),1.0,None,0.8)]
avg={}
for name,src,dk,lt,k,_,ns in L:
    im=Image.open(S+src+'_diff.jpg').convert('RGB').resize((1024,1024),Image.LANCZOS).filter(ImageFilter.MedianFilter(3))
    a=np.asarray(im).astype(np.float32)/255
    lum=a@np.array([0.299,0.587,0.114],np.float32)
    lo,hi=np.percentile(lum,2),np.percentile(lum,98)
    t=np.clip((lum-lo)/(hi-lo),0,1); t=0.5+(t-0.5)*k
    # 원래 색상의 미세한 변화를 조금 남김(완전 단색 그러데이션은 플라스틱처럼 보임)
    hue=a/np.maximum(lum[...,None],1e-3); hue=hue/np.maximum(hue.mean(axis=(0,1)),1e-3)
    out=srgb(dk)+(srgb(lt)-srgb(dk))*t[...,None]
    out=out*(1+0.12*(hue-1))
    out=np.clip(out,0,1)
    Image.fromarray((out*255).astype(np.uint8)).save(name+'.jpg',quality=92)
    avg[name]=out.reshape(-1,3).mean(0)
    n=Image.open(S+src+'_nor_gl.jpg').convert('RGB').resize((1024,1024),Image.LANCZOS)
    nn=np.asarray(n).astype(np.float32)/255*2-1
    nn[...,0]*=ns; nn[...,1]*=ns; nn/=np.linalg.norm(nn,axis=-1,keepdims=True)
    Image.fromarray(((nn*0.5+0.5)*255).astype(np.uint8)).save(name+'_n.png')
for k,v in avg.items(): print(k, np.round(v,3))
