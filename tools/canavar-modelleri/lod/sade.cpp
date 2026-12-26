// Bir yüzeyin sade kademelerini (LOD) hesaplar: sade giris.ham cikis.lod (yap.sh çağırır; meshoptimizer 1.0+).
// Köşe eklemez ve oynatmaz, yalnız daha az üçgenli sıra dizileri yazar. Önce doku dikişlerini korur ("d"); hedefe öyle
// inilemiyorsa dikişlerden de geçer ("s"), hatası doku kaymasını da saydığı için o kademe daha uzakta devreye girer.
// Hata 0,4 ile küçültülür: meshoptimizer renk/normal farkını da uzaklık gibi sayar, 10 modelin yan yana görüntüsünde
// (1080p, 12 ve 20 m) bu ölçekle fark görülmüyor, üçgen ise %33 ve %49 azalıyor.
#include "meshoptimizer.h"
#include <cstdio>
#include <vector>
#include <cstring>
#include <cmath>
using namespace std;
int main(int c,char**v){ 
  FILE*f=fopen(v[1],"rb"); unsigned n,m; fread(&n,4,1,f);fread(&m,4,1,f);
  vector<float>p(n*3),q(n*3),u(n*2); vector<unsigned>I(m); fread(p.data(),4,n*3,f);fread(q.data(),4,n*3,f);fread(u.data(),4,n*2,f);fread(I.data(),4,m,f);fclose(f);
  float olcek=meshopt_simplifyScale(p.data(),n,12);
  vector<float>a(n*5); for(unsigned i=0;i<n;i++){for(int k=0;k<3;k++)a[i*5+k]=q[i*3+k]; a[i*5+3]=u[i*2];a[i*5+4]=u[i*2+1];}
  float w[5]={.3f,.3f,.3f,1.f,1.f};
  // uv dikişleri: aynı konumda farklı uv
  vector<unsigned>r(n); meshopt_generateVertexRemap(r.data(),0,n,p.data(),n,12);
  vector<int>ilk(n,-1); vector<unsigned char>dikis(n,0); vector<char>grup(n,0);
  for(unsigned i=0;i<n;i++){int&k=ilk[r[i]]; if(k<0)k=i; else if(fabs(u[k*2]-u[i*2])+fabs(u[k*2+1]-u[i*2+1])>1e-3)grup[r[i]]=1;}
  int nd=0; for(unsigned i=0;i<n;i++) if(grup[r[i]]){dikis[i]=meshopt_SimplifyVertex_Protect;nd++;}
  FILE*o=fopen(v[2],"wb");
  vector<vector<unsigned>>L;vector<float>E; size_t once=m; float eh=0;
  printf("%s v=%u t=%u dikis=%d:",v[1],n,m/3,nd);
  for(float oran:{.5f,.25f,.125f,.06f}){
    size_t hedef=size_t(m/3*oran)*3; vector<unsigned>s(m); float e; size_t k;
    int bay=meshopt_SimplifyPermissive|meshopt_SimplifyPrune;
    k=meshopt_simplifyWithAttributes(s.data(),I.data(),m,p.data(),n,12,a.data(),20,w,5,dikis.data(),hedef,0.05f,bay,&e);
    char yol='d';
    if(k>hedef*1.15){k=meshopt_simplifyWithAttributes(s.data(),I.data(),m,p.data(),n,12,a.data(),20,w,5,nullptr,hedef,0.08f,bay,&e);yol='s';}
    if(k>once*0.8)break; 
    s.resize(k); meshopt_optimizeVertexCache(s.data(),s.data(),k,n);
    e*=olcek*0.4f; if(e<eh*1.2f)e=eh*1.2f; eh=e; once=k; L.push_back(s);E.push_back(e); printf(" [%.3f %zu%c]",e,k/3,yol);
  }
  puts("");
  unsigned l=L.size(); fwrite(&l,4,1,o); for(unsigned i=0;i<l;i++){unsigned k=L[i].size(); fwrite(&E[i],4,1,o);fwrite(&k,4,1,o);fwrite(L[i].data(),4,k,o);} fclose(o);
}
