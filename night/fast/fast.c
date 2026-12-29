// The opening of a run as decisions: 20 seconds in the caves at a time, leave or stay, and what leaving then is worth.
#include <stdio.h>
#include <stdlib.h>
#include <math.h>
#include <string.h>
typedef struct{float t;short l,d,dl,dd,k;}St; static double b[9],c[9]; static float*res;static int nr,ns,np; static float*s0;static St*P;static int *bin[3][16][20][4],nb[3][16][20][4];
static unsigned long long s=88172645463325252ull; static inline unsigned rnd(){s^=s<<13;s^=s>>7;s^=s<<17;return s>>32;} static inline double u(){return rnd()/4294967296.0;}
static int LB(int l){int k=(l-100)/20;return k<0?0:k>10?10:k;} static int DB(int d){return d<0?0:d>14?14:d;} static int TB(float t){return t<5?0:t<12?1:t<25?2:3;}
static double f7(const double*c,double L,double D,double T,int K){double l=fmin(L,300)/100,d=fmin(D,14)/10;return c[0]+c[1]*l+c[2]*l*l+c[3]*d+c[4]*d*d+c[5]*l*d+c[6]*T/30+(K==0)*c[7]+(K==2)*c[8];}
typedef struct{int life,def;double cave,sturdy;int need[11];int table;}Pol;
static int leave(const Pol*p,int l,int d,double t){ if(t>=p->cave)return 1; if(p->table)return d>=p->need[LB(l)]; if(l>=p->life&&d>=p->def)return 1; return p->sturdy>0&&l>=140&&d>=4&&l+15*d>=p->sturdy;}
static double run(const Pol*p,double off,double fail,int*lost,double*cv,double*ll,double*dd){int k=rnd()%ns;double T=s0[4*k];int l=s0[4*k+1],d=s0[4*k+2],K=s0[4*k+3];double t=0;
 while(!leave(p,l,d,t)){int L=LB(l),D=DB(d),q=TB(t); int*v=bin[K][L][D][q],n=nb[K][L][D][q];
  if(n<40){for(int r=1;r<15&&n<40;r++){for(int e=-1;e<=1&&n<40;e+=2){int D2=D+e*r;if(D2<0||D2>14)continue;if(nb[K][L][D2][q]>n){n=nb[K][L][D2][q];v=bin[K][L][D2][q];}} if(n<40&&q>0&&nb[K][L][D][q-1]>n){n=nb[K][L][D][q-1];v=bin[K][L][D][q-1];} if(n<40&&L>=r&&nb[K][L-r][D][q]>n){n=nb[K][L-r][D][q];v=bin[K][L-r][D][q];}}}
  if(n){St*x=&P[v[rnd()%n]];l+=x->dl;d+=x->dd;} t+=1/3.0;}
 *cv=t;*ll=l;*dd=d;T+=t; double z=1/(1+exp(-f7(c,l,d,T,K))); *lost=u()<z; double w=f7(b,l,d,T,K)+off+res[rnd()%nr]; return *lost?fail:T+fmax(15,w);}
static void eval(const Pol*p,double off,int n,double*o){double a=0,w=0,cv=0,L=0,D=0,x=0;int k=0;for(int i=0;i<n;i++){int lost;double q,l,d,t=run(p,off,110,&lost,&q,&l,&d);x+=t;cv+=q;L+=l;D+=d;if(!lost){a+=t;k++;}}o[0]=a/k;o[1]=100.0*k/n;o[2]=cv/n;o[3]=L/n;o[4]=D/n;o[5]=x/n;}
int main(int ac,char**av){FILE*f=fopen("prices.txt","r");for(int i=0;i<9;i++)fscanf(f,"%lf",b+i);for(int i=0;i<9;i++)fscanf(f,"%lf",c+i);fscanf(f,"%d",&nr);res=malloc(4*nr);for(int i=0;i<nr;i++)fscanf(f,"%f",res+i);fscanf(f,"%d",&ns);s0=malloc(16*ns);for(int i=0;i<4*ns;i++)fscanf(f,"%f",s0+i);fscanf(f,"%d",&np);P=malloc(sizeof(St)*np);
 for(int i=0;i<np;i++){int a,e,g,h,k;fscanf(f,"%f %d %d %d %d %d",&P[i].t,&a,&e,&g,&h,&k);P[i].k=k;P[i].l=a;P[i].d=e;P[i].dl=g;P[i].dd=h;nb[k][LB(a)][DB(e)][TB(P[i].t)]++;}
 for(int k=0;k<3;k++)for(int a=0;a<16;a++)for(int e=0;e<20;e++)for(int q=0;q<4;q++){bin[k][a][e][q]=malloc(4*nb[k][a][e][q]+4);nb[k][a][e][q]=0;} for(int i=0;i<np;i++){int a=LB(P[i].l),e=DB(P[i].d),q=TB(P[i].t),k=P[i].k;bin[k][a][e][q][nb[k][a][e][q]++]=i;}
 double o[6]; if(!strcmp(av[1],"eval")){Pol p={0};int life,def;double off;while(scanf("%d %d %lf %lf %lf",&life,&def,&p.cave,&p.sturdy,&off)==5){p.life=life;p.def=def;eval(&p,off,200000,o);printf("%.2f %.1f %.1f %.0f %.1f %.2f\n",o[0],o[1],o[2],o[3],o[4],o[5]);}}
 else {double off=atof(av[2]);int rounds=atoi(av[3]);Pol best={0};best.table=1;best.cave=40;for(int i=0;i<11;i++)best.need[i]=i<3?99:7;eval(&best,off,2000000,o);double top=o[5];printf("start %.2f win %.1f all %.2f\n",o[0],o[1],o[5]);long games=0;
  for(int r=0;r<rounds;r++){Pol q=best;int m=1+rnd()%3;while(m--){int i=rnd()%12;if(i==11)q.cave=fmax(3,fmin(60,q.cave+(int)(rnd()%13)-6));else q.need[i]=rnd()%6==0?99:rnd()%13;} eval(&q,off,20000,o);games+=20000;if(o[5]>top+0.15)continue; eval(&q,off,1000000,o);games+=1000000;if(o[5]<top-0.01){top=o[5];best=q;}}
  eval(&best,off,3000000,o);printf("best %.2f win %.1f caves %.1f life %.0f def %.1f all %.2f cave %.0f need",o[0],o[1],o[2],o[3],o[4],o[5],best.cave);for(int i=0;i<11;i++)printf(" %d:%d",100+20*i,best.need[i]);printf("\n%ld games\n",games);}
}
