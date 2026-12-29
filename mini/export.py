import torch,struct,sys
sd=torch.load(sys.argv[1]); 
with open(sys.argv[2],'wb') as f:
    ls=[sd[k+'.weight'] for k in 'abp']; bs=[sd[k+'.bias'] for k in 'abp']; f.write(struct.pack('<5i',3,ls[0].shape[1],*[l.shape[0] for l in ls]))
    for w,b in zip(ls,bs): f.write(w.numpy().astype('<f4').tobytes()); f.write(b.numpy().astype('<f4').tobytes())
