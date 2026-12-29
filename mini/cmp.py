import torch,sys; from env import *
def net(f):
    sd=torch.load(f); 
    def logits(o):
        x=torch.from_numpy(o); return (torch.relu(torch.relu(x@sd['a.weight'].T+sd['a.bias'])@sd['b.weight'].T+sd['b.bias'])@sd['p.weight'].T+sd['p.bias'])
    return lambda o: logits(o).argmax(-1).numpy(), lambda o: torch.distributions.Categorical(logits=logits(o)).sample().numpy()
if __name__=='__main__':
    for f in sys.argv[1:]:
        g,s=net(f)
        for nm,F in(('best move',g),('sampled',s)):
            a,_=exam('train.bin',F,3); b,_=exam('exam.bin',F,12); print(f.split('/')[-1],nm,'| practice places: lived %.3f lost %.3f speed %.2f'%(a['lived'],a['lost'],a['speed']),'| unseen places: lived %.3f lost %.3f speed %.2f'%(b['lived'],b['lost'],b['speed']))
