import { Component, computed, inject, signal } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { CommonModule, CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpInterceptorFn, provideHttpClient, withInterceptors } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';

const API='http://localhost:5080/api';
interface Session {accessToken:string;userName:string;role:string}
interface Claim {
  id:number;reference:string;memberId:number;memberName:string;hospitalId:number;hospitalName:string;
  policyId:number;policyNumber:string;serviceDate:string;amount:number;description:string;
  status:'Pending'|'Approved'|'Rejected';rejectionReason:string|null;rowVersion:string;createdAt:string;
}
interface ClaimInput {memberId:number|null;hospitalId:number|null;policyId:number|null;serviceDate:string;amount:number|null;description:string;rowVersion?:string}
interface Lookup {id:number;name:string}
interface Policy extends Lookup {memberId:number;validFrom:string;validTo:string;maxClaimAmount:number}
interface Lookups {members:Lookup[];hospitals:Lookup[];policies:Policy[]}
interface Audit {action:string;actor:string;createdAt:string}
interface RefMember {id:number;memberNumber:string;name:string}
interface RefHospital {id:number;name:string}
interface RefPolicy {id:number;memberId:number;policyNumber:string;validFrom:string;validTo:string;maxClaimAmount:number}
const SESSION_KEY='mediclaim-session';
function restoreSession():Session|null {
  try {const value=sessionStorage.getItem(SESSION_KEY);return value?JSON.parse(value) as Session:null;}
  catch {sessionStorage.removeItem(SESSION_KEY);return null;}
}
const restoredSession=restoreSession();
let token=restoredSession?.accessToken||'';

const authInterceptor:HttpInterceptorFn=(request,next)=>next(token && request.url.startsWith(API+'/') ?
  request.clone({setHeaders:{Authorization:'Bearer '+token}}): request);
@Component({
  selector:'app-root', standalone:true, imports:[CommonModule,FormsModule,CurrencyPipe,DatePipe],
  templateUrl:'./app.html'
})
class App {
  private http=inject(HttpClient);
  session=signal<Session|null>(restoredSession); claims=signal<Claim[]>([]); lookups=signal<Lookups>({members:[],hospitals:[],policies:[]});
  constructor(){if(restoredSession)void this.run(()=>this.load());}
  filter=signal('All'); query=signal(''); page=signal(1); busy=signal(false); error=signal(''); notice=signal('');
  editor=signal<'new'|'edit'|null>(null); selected=signal<Claim|null>(null); audit=signal<Audit[]>([]);
  confirm=signal<{claim:Claim;kind:'Approved'|'Rejected'|'Delete'}|null>(null);
  username='officer'; password=''; reason=''; form:ClaimInput=this.blank();
  workspace=signal<'Claims'|'Reference'>('Claims'); referenceTab=signal<'Members'|'Hospitals'|'Policies'>('Members');
  members=signal<RefMember[]>([]); hospitals=signal<RefHospital[]>([]); policiesList=signal<RefPolicy[]>([]);
  refEditor=signal<{kind:'Member'|'Hospital'|'Policy';id:number|null}|null>(null);
  memberForm={memberNumber:'',fullName:''}; hospitalForm={name:''};
  policyForm={memberId:null as number|null,policyNumber:'',validFrom:new Date().toISOString().slice(0,10),validTo:'2099-12-31',maxClaimAmount:null as number|null};
  blank():ClaimInput {return {memberId:null,hospitalId:null,policyId:null,serviceDate:new Date().toISOString().slice(0,10),amount:null,description:''};}
  visible=computed(()=>{const q=this.query().trim().toLowerCase();return this.claims().filter(c=>(this.filter()==='All'||c.status===this.filter()) &&
    [c.reference,c.memberName,c.hospitalName,c.description].some(v=>v.toLowerCase().includes(q)));});
  pages=computed(()=>Math.max(1,Math.ceil(this.visible().length/8)));
  paged=computed(()=>this.visible().slice((this.page()-1)*8,this.page()*8));
  count=(status:string)=>this.claims().filter(c=>c.status===status).length;
  pendingAmount=computed(()=>this.claims().filter(c=>c.status==='Pending').reduce((s,c)=>s+c.amount,0));
  policies(){return this.lookups().policies.filter(p=>p.memberId===this.form.memberId);}
  changeFilter(status:string){this.filter.set(status);this.page.set(1);}
  search(value:string){this.query.set(value);this.page.set(1);}
  changeMember(){this.form.policyId=null;}
  async run(work:()=>Promise<void>){if(this.busy())return;this.busy.set(true);this.error.set('');try{await work();}catch(e:any){
    if(e.status===401){this.logout();this.error.set('Sign in again or check your login details.');}
    else this.error.set(e.error?.detail||e.error?.title||e.message||'Request failed. Check API and SQL Server.');
  }finally{this.busy.set(false);}}
  async login(){await this.run(async()=>{const s=await firstValueFrom(this.http.post<Session>(API+'/auth/login',{userName:this.username,password:this.password}));
    token=s.accessToken;sessionStorage.setItem(SESSION_KEY,JSON.stringify(s));this.session.set(s);this.password='';await this.load();});}
  logout(){token='';sessionStorage.removeItem(SESSION_KEY);this.session.set(null);this.claims.set([]);this.editor.set(null);this.selected.set(null);this.confirm.set(null);this.notice.set('');this.error.set('');}
  async load(){const [rows,refs]=await Promise.all([firstValueFrom(this.http.get<Claim[]>(API+'/claims')),firstValueFrom(this.http.get<Lookups>(API+'/claims/lookups'))]);this.claims.set(rows);this.lookups.set(refs);if(this.session()?.role==='Admin')await this.loadReferenceData();this.page.set(Math.min(this.page(),this.pages()));}
  async loadReferenceData(){const [members,hospitals,policies]=await Promise.all([firstValueFrom(this.http.get<RefMember[]>(API+'/reference/members')),firstValueFrom(this.http.get<RefHospital[]>(API+'/reference/hospitals')),firstValueFrom(this.http.get<RefPolicy[]>(API+'/reference/policies'))]);this.members.set(members);this.hospitals.set(hospitals);this.policiesList.set(policies);}
  refresh(){return this.run(()=>this.load());}
  openNew(){this.selected.set(null);this.form=this.blank();this.editor.set('new');this.error.set('');}
  openEdit(c:Claim){this.selected.set(c);this.form={memberId:c.memberId,hospitalId:c.hospitalId,policyId:c.policyId,serviceDate:c.serviceDate,amount:c.amount,description:c.description,rowVersion:c.rowVersion};this.editor.set('edit');this.error.set('');}
  closeEditor(){this.editor.set(null);this.selected.set(null);}
  save(){return this.run(async()=>{const id=this.selected()?.id;await firstValueFrom(id?this.http.put(API+'/claims/'+id,this.form):this.http.post(API+'/claims',this.form));this.closeEditor();await this.load();this.notice.set('Claim saved successfully.');});}
  view(c:Claim){return this.run(async()=>{const logs=await firstValueFrom(this.http.get<Audit[]>(API+'/claims/'+c.id+'/audit'));this.audit.set(logs);this.selected.set(c);});}
  ask(c:Claim,kind:'Approved'|'Rejected'|'Delete'){this.confirm.set({claim:c,kind});this.reason='';this.error.set('');}
  decide(){return this.run(async()=>{const action=this.confirm();if(!action)return;const {claim,kind}=action;
    if(kind==='Delete')await firstValueFrom(this.http.delete(API+'/claims/'+claim.id,{params:{rowVersion:claim.rowVersion}}));
    else await firstValueFrom(this.http.post(API+'/claims/'+claim.id+'/decision',{status:kind,reason:this.reason,rowVersion:claim.rowVersion}));
    this.confirm.set(null);this.selected.set(null);await this.load();this.notice.set('Claim '+(kind==='Delete'?'deleted':kind.toLowerCase())+'.');});}
  openReference(){this.workspace.set('Reference');this.error.set('');}
  openClaims(){this.workspace.set('Claims');}
  openRefEditor(kind:'Member'|'Hospital'|'Policy',id:number|null=null){this.refEditor.set({kind,id});this.error.set('');if(kind==='Member'){const row=this.members().find(x=>x.id===id);this.memberForm=row?{memberNumber:row.memberNumber,fullName:row.name}:{memberNumber:'',fullName:''};}if(kind==='Hospital'){const row=this.hospitals().find(x=>x.id===id);this.hospitalForm=row?{name:row.name}:{name:''};}if(kind==='Policy'){const row=this.policiesList().find(x=>x.id===id);this.policyForm=row?{memberId:row.memberId,policyNumber:row.policyNumber,validFrom:row.validFrom,validTo:row.validTo,maxClaimAmount:row.maxClaimAmount}:{memberId:null,policyNumber:'',validFrom:new Date().toISOString().slice(0,10),validTo:'2099-12-31',maxClaimAmount:null};}}
  saveReference(){return this.run(async()=>{const editor=this.refEditor();if(!editor)return;const route=editor.kind==='Policy'?'policies':editor.kind==='Hospital'?'hospitals':'members';const base=API+'/reference/'+route;let body:any;if(editor.kind==='Member')body={memberNumber:this.memberForm.memberNumber,fullName:this.memberForm.fullName};if(editor.kind==='Hospital')body={name:this.hospitalForm.name};if(editor.kind==='Policy')body=this.policyForm;if(editor.id)await firstValueFrom(this.http.put(base+'/'+editor.id,body));else await firstValueFrom(this.http.post(base,body));this.refEditor.set(null);await this.loadReferenceData();await this.load();this.notice.set(editor.kind+' saved successfully.');});}
  deleteReference(kind:'Member'|'Hospital'|'Policy',id:number){if(!window.confirm('Delete this '+kind.toLowerCase()+'?'))return;return this.run(async()=>{const route=kind==='Policy'?'policies':kind==='Hospital'?'hospitals':'members';const base=API+'/reference/'+route+'/'+id;await firstValueFrom(this.http.delete(base));await this.loadReferenceData();await this.load();this.notice.set(kind+' deleted.');});}
  changeReferenceTab(tab:'Members'|'Hospitals'|'Policies'){this.referenceTab.set(tab);}
  referenceTabs=['Members','Hospitals','Policies'] as const;
}

bootstrapApplication(App,{providers:[provideHttpClient(withInterceptors([authInterceptor]))]});
