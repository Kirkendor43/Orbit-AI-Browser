using System.Windows.Automation;
using System.Runtime.InteropServices;
using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

class Orbit : Form {
 static Color Hex(string v){return ColorTranslator.FromHtml(v);}
 static Color ink=Hex("#0A0D16"), slate=Hex("#1A2031"), mint=Hex("#71E8D0");
 string[] colors={"#71E8D0","#BC9AFF","#FFAC85","#86C5FF","#FF92BD","#E8DF83"};
 List<View> views=new List<View>();
 Panel field=new Panel{Dock=DockStyle.Fill};
 CoreWebView2Environment engine;
 ToolTip tips=new ToolTip();
 Button layout,add;
 readonly ContextMenuStrip layoutMenu=new ContextMenuStrip();
 static bool controlTest;
 readonly Panel deck=new Panel{Height=192,Dock=DockStyle.Bottom,BackColor=slate,Visible=false};
 readonly TextBox draft=new TextBox{Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=ink,ForeColor=Color.White,MaxLength=50000,AccessibleName="Shared prompt"};
 sealed class MasterSwitch:CheckBox{public void Toggle(){OnClick(EventArgs.Empty);}}
 readonly MasterSwitch master=new MasterSwitch{Text="Master • all chats",ForeColor=mint,AutoSize=true,Left=14,Top=10};
 readonly CheckBox liveFill=new CheckBox{Text="Live fill",AutoSize=true};
 readonly FlowLayoutPanel recipients=new FlowLayoutPanel{AutoScroll=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,BackColor=ink};
 readonly Timer typing=new Timer{Interval=600};
 Label outcome;
 Button fill,send;
 bool busy,refreshing,queued;
 static readonly System.Web.Script.Serialization.JavaScriptSerializer json=new System.Web.Script.Serialization.JavaScriptSerializer();
 static string routeScript;
 void SetupControl(Panel bar){
  using(var r=new StreamReader(typeof(Orbit).Assembly.GetManifestResourceStream("route.js")))routeScript=r.ReadToEnd();
  var toggle=Key(bar,"◎   Control",300,15,130,"Show or hide the control pane",()=>{
   deck.Visible=!deck.Visible;
   if(deck.Visible){RefreshTargets();draft.Focus();}
   else{liveFill.Checked=false;typing.Stop();}
  });
  toggle.ForeColor=mint;
  Controls.Add(deck);deck.BringToFront();field.BringToFront();
  var heading=new Label{Text="SHARED PROMPT",Font=new Font("Consolas",10,FontStyle.Bold),ForeColor=mint,AutoSize=true};
  outcome=new Label{AutoEllipsis=true,ForeColor=Color.LightSteelBlue,Text="Select chats, then fill or send."};
  deck.Controls.AddRange(new Control[]{master,recipients,heading,draft,liveFill,outcome});
  fill=Key(deck,"Fill",0,149,85,"Fill checked chat boxes without sending",()=>Dispatch(false,false));
  send=Key(deck,"Send",0,149,115,"Send the prompt to checked chats",()=>Dispatch(true,false));
  send.BackColor=mint;send.ForeColor=ink;send.FlatAppearance.MouseOverBackColor=Color.LightCyan;
  Action place=()=>{
   int w=deck.ClientSize.Width,x=Math.Min(370,w/3)+14;
   recipients.Bounds=new Rectangle(12,38,x-25,142);
   heading.Location=new Point(x,12);liveFill.Location=new Point(w-105,8);
   draft.Bounds=new Rectangle(x,38,Math.Max(1,w-x-14),102);
   outcome.Bounds=new Rectangle(x,155,Math.Max(1,w-x-232),25);
   send.Left=w-129;fill.Left=w-221;
   foreach(var v in views)v.pick.Width=recipients.Width-25;
  };
  deck.Resize+=(s,e)=>place();place();
  master.Click+=(s,e)=>{
   refreshing=true;
   foreach(var v in views)v.pick.Checked=master.Checked&&v.Known;
   refreshing=false;UpdateCount();
  };
  liveFill.CheckedChanged+=(s,e)=>{
   typing.Stop();queued=false;
   outcome.Text=liveFill.Checked?"Draft shared as you type":"Live fill off";
   if(liveFill.Checked&&draft.TextLength>0)typing.Start();
  };
  draft.TextChanged+=(s,e)=>{
   if(liveFill.Checked){typing.Stop();typing.Start();}
  };
  typing.Tick+=(s,e)=>{typing.Stop();if(liveFill.Checked)Dispatch(false,true);};
  Disposed+=(s,e)=>typing.Dispose();
  tips.SetToolTip(liveFill,"Selected chats receive your draft after a pause. Only Send submits it.");
 }
 void RefreshTargets(){
  if(recipients.IsDisposed)return;
  recipients.SuspendLayout();
  for(int i=0;i<views.Count;i++){
   var v=views[i];
   if(v.pick.Parent==null)recipients.Controls.Add(v.pick);
   recipients.Controls.SetChildIndex(v.pick,i);
   v.pick.Width=recipients.Width-25;v.RefreshTarget();
  }
  recipients.ResumeLayout();UpdateCount();
 }
 void UpdateCount(){
  if(refreshing||send==null||IsDisposed)return;
  int n=views.Count(v=>v.pick.Checked&&v.pick.Enabled);
  master.Enabled=!busy&&views.Any(v=>v.Known);
  master.Checked=views.Any(v=>v.Known)&&views.Where(v=>v.Known).All(v=>v.pick.Checked);
  fill.Enabled=send.Enabled=!busy&&n>0;send.Text="Send ("+n+")";
 }
 async void Dispatch(bool submit,bool automatic){
  if(busy){if(automatic)queued=true;return;}
  typing.Stop();
  var targets=views.Where(v=>v.pick.Enabled&&v.pick.Checked).ToArray();
  string text=draft.Text;
  if(targets.Length==0||(!automatic&&String.IsNullOrWhiteSpace(text))){outcome.Text="Select chats and enter a prompt.";return;}
  busy=true;master.Enabled=recipients.Enabled=false;
  fill.Enabled=send.Enabled=false;
  outcome.Text=submit?"Sending…":"Filling…";
  try{
   var results=await Task.WhenAll(targets.Select(v=>v.Route(text,submit)));
   if(IsDisposed)return;
   int ok=results.Count(r=>submit?(r=="Submitted"||r=="Send clicked"||r=="Page changed • verify"):r=="Filled");
   outcome.Text=ok+" of "+targets.Length+(submit?" send actions":" filled")+(ok<targets.Length?" • check list":"");
   if(submit)foreach(var v in targets)if(v.status=="Send clicked")v.pick.Checked=false;
  }finally{
   busy=false;
   if(!IsDisposed){
    master.Enabled=recipients.Enabled=true;UpdateCount();
    if(queued&&liveFill.Checked){queued=false;typing.Start();}
   }
  }
 }

 static bool menuTest;
 Label count;
 View solo;
 int sequence,mode;
 bool test;
 string home,folder,report;
 static string[] modes={"▦   Grid","▥   Columns","☷   Rows"};
 [STAThread] static void Main(string[] args){
  if(args.Contains("--native-prompt")){
   try{
    var request=json.Deserialize<string[]>(new StreamReader(Console.OpenStandardInput(),System.Text.Encoding.UTF8).ReadLine());
    Console.WriteLine(View.NativePrompt(new IntPtr(long.Parse(request[0])),request[1],request[2],request[3]=="send",request[4]=="test"));
   }catch(Exception ex){Console.WriteLine("Check Harness "+ex.GetType().Name);}
   return;
  }
  Application.EnableVisualStyles();
  if(args.Contains("--input-test-window")){
   var window=new Form{Text="Orbit typing test",ShowInTaskbar=true,MinimumSize=new Size(620,606)};
   var input=new TextBox{Dock=DockStyle.Fill,Multiline=false};
   input.GotFocus+=(s,e)=>input.Select(input.TextLength,0);
   input.TextChanged+=(s,e)=>window.Text=input.Text;
   input.AccessibleName="Describe what you want";
   var mockSend=new Button{Text="Send message",AccessibleName="Send message",Dock=DockStyle.Bottom};
   mockSend.Click+=(s,e)=>window.Text="Local success";
   window.Controls.Add(input);
   window.Controls.Add(mockSend);
   window.Shown+=(s,e)=>input.Focus();
   Application.Run(window);
   return;
  }
  controlTest=args.Contains("--test-control");
  menuTest=args.Contains("--test-menu");
  Application.Run(new Orbit(controlTest||menuTest||args.Contains("--test")));
 }
 Button Key(Control parent,string caption,int x,int y,int width,string hint,Action action){
  var b=new Button{Text=caption,Bounds=new Rectangle(x,y,width,32),FlatStyle=FlatStyle.Flat,BackColor=slate,ForeColor=Color.White,Cursor=Cursors.Hand,TabStop=false,AccessibleName=hint};
  b.FlatAppearance.BorderSize=0;
  b.FlatAppearance.MouseOverBackColor=Hex("#405077");
  tips.SetToolTip(b,hint);
  b.Click+=(s,e)=>action();
  parent.Controls.Add(b);
  return b;
 }
 Orbit(bool testing){
  test=testing;
  report=Path.Combine(Application.StartupPath,"test.log");
  folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrbitAI",test?"Test":"Browser");
  using(var r=new StreamReader(typeof(Orbit).Assembly.GetManifestResourceStream("home.html")))home=r.ReadToEnd();
  Text="Orbit   /   AI Browser"; MinimumSize=new Size(780,530);
  Font=new Font("Segoe UI",10); BackColor=ink; ForeColor=Color.White;
  WindowState=test?FormWindowState.Normal:FormWindowState.Maximized;
  Size=new Size(1160,780);
  var bar=new Panel{Dock=DockStyle.Top,Height=62};
  Controls.Add(field);Controls.Add(bar);
  bar.Controls.Add(new Label{Text="◉  O R B I T",Font=new Font("Segoe UI",15,FontStyle.Bold),ForeColor=mint,Bounds=new Rectangle(16,14,155,38)});
  count=new Label{Bounds=new Rectangle(174,22,145,30),ForeColor=Hex("#A3ADC9"),Font=new Font("Consolas",10)};
  bar.Controls.Add(count);
  // Windows still uses the menu after Closed while dispatching the click.
  Disposed+=(s,e)=>layoutMenu.Dispose();
  foreach(var name in modes)layoutMenu.Items.Add(name,null,(s,e)=>{
   mode=Array.IndexOf(modes,name);solo=null;Arrange();
  });
  layout=Key(bar,modes[0]+"  ▾",0,15,130,"Arrange all views",()=>layoutMenu.Show(layout,0,34));
  add=Key(bar,"＋  New view",0,15,132,"Open another browser",()=>Add(null));
  add.BackColor=mint;add.ForeColor=ink;add.FlatAppearance.MouseOverBackColor=Color.LightCyan;
  bar.Resize+=(s,e)=>{layout.Left=bar.Width-292;add.Left=bar.Width-150;};
  layout.Left=bar.Width-292;add.Left=bar.Width-150;
  SetupControl(bar);add.Enabled=false;
  field.Scroll+=(s,e)=>Align();
  field.Resize+=(s,e)=>Arrange();
  Move+=(s,e)=>{Align();foreach(var v in views)if(v.c!=null)v.c.NotifyParentWindowPositionChanged();};
  FormClosing+=(s,e)=>{foreach(var v in views.ToArray())Drop(v);};
  Shown+=async(s,e)=>{
   try{
    engine=await CoreWebView2Environment.CreateAsync(null,folder);
    add.Enabled=true;
    if(!test&&Environment.GetCommandLineArgs().Contains("--columns")){
     mode=1;deck.Visible=true;
     foreach(var site in "chatgpt.com claude.ai gemini.google.com copilot.com www.perplexity.ai grok.com muse.ai www.meta.ai chat.deepseek.com".Split(' '))Add("https://"+site+"/");
     Add(null);
    }else{Add(null);Add(null);}
    if(controlTest)await TestControl();else if(menuTest)await TestMenu();else if(test)await Test();
   }catch(Exception ex){
    if(test)File.WriteAllText(report,ex.ToString());else MessageBox.Show(ex.Message,"Orbit startup");
   }finally{if(test)Close();}
  };
 }
 View Add(string url){
  solo=null;
  var v=new View(this,++sequence);
  views.Add(v);field.Controls.Add(v);Arrange();
  RefreshTargets();v.Start(url);
  return v;
 }
 void Drop(View v){
  if(!views.Remove(v))return;
  if(solo==v)solo=null;
  v.Detach();if(v.c!=null){v.c.Close();v.c=null;}
  v.pick.Dispose();v.Dispose();Arrange();UpdateCount();
 }
 void Align(){foreach(var v in views)v.AlignHarness();}
 bool arranging;
 void Arrange(){
  if(arranging)return;
  arranging=true;
  try{LayoutPanes();}finally{arranging=false;}
  Align();
 }
 void LayoutPanes(){
  int n=views.Count;
  count.Text=n.ToString("00")+"  /  VIEWS";
  layout.Text=modes[mode]+"  ▾";
  if(n==0)return;
  int cols=mode==1?n:mode==2?1:(int)Math.Ceiling(Math.Sqrt(n));
  int rows=(n+cols-1)/cols;
  field.AutoScroll=false;
  int w=Math.Max(field.Width-20,solo==null?cols*365:365);
  int h=Math.Max(field.Height-20,solo==null?rows*235:235);
  for(int i=0;i<n;i++){
   View v=views[i];
   v.Visible=solo==null||solo==v;
   v.focus.Text=solo==v?"▦":"⛶";
   int row=i/cols,k=Math.Min(cols,n-row*cols),col=i%cols;
   v.Bounds=solo!=null?new Rectangle(10,0,w,h):new Rectangle(10+col*w/k,row*h/rows,w/k-8,h/rows-8);
  }
  field.AutoScroll=true;
 }
 class View:Panel{
  public CheckBox pick=new CheckBox{Height=26,AutoEllipsis=true,Margin=new Padding(4,1,0,1)};
  public string status="";
  public bool Known;
  int number;
  string target="",label="",previous="";
  public bool fixture;
  public void RefreshTarget(){
   if(IsDisposed||pick.IsDisposed)return;
   string url=child!=IntPtr.Zero?"Harness":fixture?"Fixture":web==null?"":web.Source;
   if(target!=url){
    target=url;previous="";if(!reporting)status="";Known=false;label="Launchpad";
    if(url=="Harness"||url=="Fixture"){Known=true;label=url;}
    else{
     Uri u;
     if(Uri.TryCreate(url,UriKind.Absolute,out u)&&u.Scheme=="https"){
      label=u.Host;
      Known=new[]{"chatgpt.com","chat.openai.com","claude.ai","gemini.google.com","copilot.microsoft.com","copilot.com","www.copilot.com","www.perplexity.ai","perplexity.ai","grok.com","muse.ai","www.muse.ai","www.meta.ai","meta.ai","chat.deepseek.com","higgsfield.ai","www.higgsfield.ai"}.Contains(label);
     }
    }
    pick.Checked=false;
   }
   pick.Enabled=label!="Launchpad";
   pick.Text=number.ToString("00")+"  "+label+(status==""?"":"  ·  "+status);
   app.tips.SetToolTip(pick,pick.Text);app.UpdateCount();
  }
  string Mark(string s){status=s;RefreshTarget();return s;}
  static string Normalize(string s){return (s??"").Replace("\r\n","\n").Trim();}
  static string HarnessRoute(IntPtr handle,string value,string prior,bool submit){
   var info=new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath,"--native-prompt"){
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
   };
   using(var helper=System.Diagnostics.Process.Start(info)){
    string line=json.Serialize(new[]{handle.ToInt64().ToString(),value,prior,submit?"send":"fill",controlTest?"test":"normal"});
    using(var writer=new StreamWriter(helper.StandardInput.BaseStream,new System.Text.UTF8Encoding(false)))writer.WriteLine(line);
    if(!helper.WaitForExit(7000)){helper.Kill();return "Check Harness";}
    return helper.StandardOutput.ReadLine()??"Check Harness";
   }
  }
  public static string NativePrompt(IntPtr handle,string value,string prior,bool submit,bool testing){
   uint pid;GetWindowThreadProcessId(handle,out pid);
   using(var proc=System.Diagnostics.Process.GetProcessById((int)pid)){
    string expected=testing?Application.ExecutablePath:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\DeepSeek Harness\DeepSeek Harness.exe");
    if(!String.Equals(expected,proc.MainModule.FileName,StringComparison.OrdinalIgnoreCase))return "Window changed";
   }
   var root=AutomationElement.FromHandle(handle);
   var fields=root.FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document)));
   var boxes=fields.Cast<AutomationElement>().Where(e=>e.Current.IsEnabled&&!e.Current.IsPassword&&!e.Current.IsOffscreen&&
     System.Text.RegularExpressions.Regex.IsMatch(e.Current.Name,@"^(Describe what|Send a message|Message|Ask|Type a message|Prompt|Tell me)",System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToList();
   if(boxes.Count!=1)return "Open Harness chat";
   object pattern;
   if(!boxes[0].TryGetCurrentPattern(ValuePattern.Pattern,out pattern))return "Manual input needed";
   var input=(ValuePattern)pattern;
   string old=Normalize(input.Current.Value);
   if(!submit){
    if(old!=""&&old!=Normalize(prior)&&old!=Normalize(value))return "Draft protected";
    if(old==Normalize(value))return "Filled";
    if(!testing){
     SetForegroundWindow(handle);
     boxes[0].SetFocus();
     System.Threading.Thread.Sleep(120);
    }
    input.SetValue(value);
    System.Threading.Thread.Sleep(220);
    string now=Normalize(input.Current.Value);
    if(now==Normalize(value))return "Filled";
    if(testing||now!=""||old!=""||value.Length>4096)return "Check input";
    // Direct text to the focused editor only. Never issue a global Enter or paste.
    var state=new ThreadInfo{size=Marshal.SizeOf(typeof(ThreadInfo))};
    uint tid=GetWindowThreadProcessId(handle,out pid);
    if(!boxes[0].Current.HasKeyboardFocus||!GetGUIThreadInfo(tid,ref state)||state.active!=handle||
       (state.focus!=handle&&!IsChild(handle,state.focus)))return "Focus Harness chat";
    IntPtr receiver=state.focus;
    uint owner;GetWindowThreadProcessId(receiver,out owner);
    if(owner!=pid)return "Check window";
    foreach(char ch in value.Replace("\r\n","\n").Replace('\r','\n')){
     if(!GetGUIThreadInfo(tid,ref state)||state.active!=handle||state.focus!=receiver)return "Focus changed";
     if(ch!='\n'&&Char.IsControl(ch))continue;
     if(!PostMessage(receiver,258,(IntPtr)(int)ch,(IntPtr)1))return "Check input";
    }
    System.Threading.Thread.Sleep(400);
    return Normalize(input.Current.Value)==Normalize(value)?"Filled":"Check input";
   }
   if(old==""||old!=Normalize(value))return "Check input";
   var buttons=root.FindAll(TreeScope.Descendants,new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),new PropertyCondition(AutomationElement.NameProperty,"Send message")));
   if(buttons.Count!=1||!buttons[0].Current.IsEnabled||buttons[0].Current.IsOffscreen||!buttons[0].TryGetCurrentPattern(InvokePattern.Pattern,out pattern))return "Filled • send manually";
   ((InvokePattern)pattern).Invoke();return "Send clicked";
  }
  async Task<string> ApplyPrompt(string url,string value,bool submit){
   if(IsDisposed||target!=url||!pick.Checked)return "Skipped";
   if(child!=IntPtr.Zero){
    IntPtr h=child;string old=previous;
    return await Task.Run(()=>HarnessRoute(h,value,old,submit));
   }
   if(web==null||(!fixture&&web.Source!=url))return "Page changed";
   string code=routeScript+"("+json.Serialize(web.Source)+","+json.Serialize(value)+","+json.Serialize(previous)+","+(submit?"true":"false")+")";
   return json.Deserialize<string>(await web.ExecuteScriptAsync(code))??"Check input";
  }
  bool reporting;
  async Task<string> Probe(string value,string op){
   if(IsDisposed||web==null||child!=IntPtr.Zero)return "Unavailable";
   string code=routeScript+"("+json.Serialize(web.Source)+","+json.Serialize(value)+",'','"+op+"')";
   return json.Deserialize<string>(await web.ExecuteScriptAsync(code))??"Unavailable";
  }
  int generation;
  async void WatchAccess(int ticket,string host){
   try{
    foreach(int ms in new[]{550,900,1700,3000,6000,10000}){
     await Task.Delay(ms);
     if(IsDisposed||ticket!=generation||child!=IntPtr.Zero||label!=host)return;
     if(await Probe("","access")=="Sign in required"&&ticket==generation&&!IsDisposed){
      Mark("Sign in required");
      app.outcome.Text=number.ToString("00")+"  "+host+" • sign in required";
      return;
     }
    }
   }catch{}
  }
  public async Task<string> Route(string value,bool submit){
   int ticket=++generation;string url=target;
   try{
    if(value.Trim()==""&&previous=="")return Mark("Skipped");
    string result=await ApplyPrompt(url,value,false);
    if(IsDisposed||target!=url)return "Page changed";
    if(child==IntPtr.Zero&&(result=="Filling"||result=="Check input"||result=="Filled")){
     for(int k=0;k<5;k++){
      await Task.Delay(120);
      if(IsDisposed||target!=url||!pick.Checked)return "Skipped";
      result=await Probe(value,"verify");
      if(result=="Filled")break;
     }
    }
    if(result=="Filled"){
     previous=value;
     if(submit){
      reporting=true;
      for(int k=0;k<8;k++){
       await Task.Delay(220);
       result=await ApplyPrompt(url,value,true);
       if(result!="Filled • send manually"||child!=IntPtr.Zero)break;
      }
      if(result=="Send clicked"){
       previous="";
       if(child==IntPtr.Zero&&!fixture){
        WatchAccess(ticket,label);
        result="Check send";
        for(int i=0;i<7;i++){
         await Task.Delay(320);
         if(IsDisposed)return "Closed";
         if(target!=url){result="Page changed • verify";break;}
         string outcome=await Probe(value,"result");
         if(outcome=="Submitted"||outcome=="Sign in required"){result=outcome;break;}
        }
       }
       if(!IsDisposed)pick.Checked=false;
      }
     }
    }
    return Mark(result);
   }catch{return IsDisposed?"Closed":Mark("Check chat");}finally{reporting=false;}
  }
  public async Task TestNative(){
   using(var p=System.Diagnostics.Process.Start(Application.ExecutablePath,"--input-test-window")){
    try{
     for(int i=0;i<50;i++){await Task.Delay(80);p.Refresh();if(p.MainWindowHandle!=IntPtr.Zero)break;}
     var h=p.MainWindowHandle;
     if(h==IntPtr.Zero)throw new Exception("Native window missing");
     await Task.Delay(400);
     string first=await Task.Run(()=>HarnessRoute(h,"sample","",false));
     if(first!="Filled")throw new Exception("Native "+first);
     if(await Task.Run(()=>HarnessRoute(h,"other","",false))!="Draft protected")throw new Exception("Native draft");
     if(await Task.Run(()=>HarnessRoute(h,"sample","",true))!="Send clicked")throw new Exception("Native button");
     await Task.Delay(300);
     if(ReadTestTitle(h)!="Local success")throw new Exception("Native send failed");
    }finally{if(!p.HasExited){p.Refresh();p.CloseMainWindow();}}
   }
  }
  public async Task CheckBlock(){
   await web.ExecuteScriptAsync("document.body.insertAdjacentHTML('afterbegin','<div role=dialog>Sign in to continue using Perplexity</div>')");
   if(await Probe("","access")!="Sign in required")throw new Exception("Sign in detection");
  }
  public async Task SetupFixture(int i){
   string html=(i==7?"<input type=password>":i%2==0?"<textarea placeholder='Ask anything'></textarea>":"<div id='prompt-textarea' contenteditable='true'>"+(i==5?"local draft":"")+"</div>")+(i==4?"":"<button aria-label='Send message' onclick='window.sends++'>Send</button>");
   await web.ExecuteScriptAsync("document.body.innerHTML="+json.Serialize(html)+";window.sends=0;");
   fixture=true;RefreshTarget();
  }
  public async Task AssertFixture(string value,int n){
   string data=await web.ExecuteScriptAsync("document.querySelector('textarea')?.value ?? document.querySelector('#prompt-textarea').innerText");
   if(Normalize(json.Deserialize<string>(data))!=Normalize(value)||await web.ExecuteScriptAsync("window.sends")!=n.ToString())throw new Exception("Fixture mismatch "+pick.Text+" "+data);
  }
  public CoreWebView2Controller c;
  CoreWebView2 web;
  Orbit app;
  Panel host;
  TextBox address;
  Label title;
  public Button focus;
  Button back,next;
  string start;
  public View(Orbit a,int id){
   app=a;number=id;pick.CheckedChanged+=(s,e)=>app.UpdateCount();
   string accent=a.colors[(id-1)%a.colors.Length];
   start=a.home.Replace("DOCKTOKEN",token).Replace("ACCENT",accent).Replace("NUMBER",id.ToString("00"));
   BackColor=slate;
   var strip=new Panel{Height=3,Dock=DockStyle.Top,BackColor=Hex(accent)};
   var top=new Panel{Dock=DockStyle.Top,Height=79};
   host=new Panel{Dock=DockStyle.Fill,BackColor=ink};
   host.Controls.AddRange(new Control[]{across,down});
   across.ValueChanged+=(s,e)=>AlignHarness();
   down.ValueChanged+=(s,e)=>AlignHarness();
   Controls.Add(host);Controls.Add(top);Controls.Add(strip);
   top.Controls.Add(new Label{Text=id.ToString("00"),Bounds=new Rectangle(12,9,32,24),Font=new Font("Consolas",12,FontStyle.Bold),ForeColor=Hex(accent)});
   title=new Label{Text="Opening…",AutoEllipsis=true,Bounds=new Rectangle(47,8,165,25)};
   top.Controls.Add(title);
   var move=a.Key(top,"⇄",0,3,36,"Move to the next position",()=>{
    int i=a.views.IndexOf(this);a.views.RemoveAt(i);a.views.Insert((i+1)%(a.views.Count+1),this);a.solo=null;a.Arrange();
   });
   focus=a.Key(top,"⛶",0,3,36,"Focus or restore all views",()=>{a.solo=a.solo==this?null:this;a.Arrange();});
   var close=a.Key(top,"×",0,3,36,"Close view",()=>a.Drop(this));
   close.FlatAppearance.MouseOverBackColor=Color.IndianRed;
   back=a.Key(top,"←",4,39,32,"Back",()=>{if(web!=null&&web.CanGoBack)web.GoBack();});
   next=a.Key(top,"→",36,39,32,"Forward",()=>{if(web!=null&&web.CanGoForward)web.GoForward();});
   a.Key(top,"↻",68,39,32,"Reload",()=>{if(web!=null){if(web.Source=="about:blank")Home();else web.Reload();}else if(c==null&&!loading)Start(null);});
   a.Key(top,"⌂",100,39,32,"Choose AI",Home);
   var box=new Panel{BackColor=ink,Top=39,Left=136,Height=31};
   address=new TextBox{BorderStyle=BorderStyle.None,BackColor=ink,ForeColor=Color.White,Left=8,Top=6,AccessibleName="Website address"};
   box.Controls.Add(address);top.Controls.Add(box);
   address.Enabled=false;
   address.Enter+=(s,e)=>BeginInvoke(new Action(()=>address.SelectAll()));
   address.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Go();}if(e.KeyCode==Keys.Escape)Sync();};
   var go=a.Key(top,"➜",0,39,34,"Go",Go);go.ForeColor=Hex(accent);
   release=a.Key(top,"Release Harness to desktop",4,39,300,"Return Harness to the desktop",Detach);
   release.Visible=false;
   watch.Tick+=(s,e)=>AlignHarness();
   Disposed+=(s,e)=>watch.Dispose();
   top.Resize+=(s,e)=>{
    int w=top.Width;release.Width=Math.Max(1,w-8);close.Left=w-39;focus.Left=w-76;move.Left=w-113;title.Width=Math.Max(0,w-164);
    go.Left=w-38;box.Width=Math.Max(0,w-175);address.Width=Math.Max(0,box.Width-16);
   };
   host.Resize+=(s,e)=>Fit();VisibleChanged+=(s,e)=>Fit();
   LocationChanged+=(s,e)=>{if(c!=null)c.NotifyParentWindowPositionChanged();};
   host.Move+=(s,e)=>{if(c!=null)c.NotifyParentWindowPositionChanged();};
  }
  IntPtr child;
  int oldStyle;
  bool maximized, pending;
  RECT original;
  Button release;
  Timer watch=new Timer{Interval=120};
  string token=Guid.NewGuid().ToString("N");
  [StructLayout(LayoutKind.Sequential)]struct RECT {public int x,y,r,b;}
  [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
  [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr h);
  [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
  [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int cmd);
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out RECT r);
  [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,int cmd);
  static IntPtr GetParent(IntPtr h){return GetWindow(h,4);}
  [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]static extern IntPtr SetOwner(IntPtr h,int index,IntPtr owner);
  [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")]static extern bool IsChild(IntPtr parent,IntPtr h);
  bool hidden;
  // Preserve top-level activation so Electron receives native keyboard focus.
  Size nativeMin;
  HScrollBar across=new HScrollBar{Visible=false};
  VScrollBar down=new VScrollBar{Visible=false};
  bool aligning;
  void Range(ScrollBar bar,int length,int page,bool bottom){
   int limit=length-page;
   bool atEnd=bottom&&(!bar.Visible||bar.Value==bar.Maximum-bar.LargeChange+1);
   int value=atEnd?limit:Math.Min(limit,bar.Value);
   bar.Maximum=length-1;bar.LargeChange=page;bar.SmallChange=32;
   bar.Value=value;bar.Visible=limit>0;
  }
  Rectangle? clip;
  IntPtr savedRegion;
  [DllImport("gdi32.dll")]static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
  [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
  [DllImport("user32.dll")]static extern int GetWindowRgn(IntPtr h,IntPtr region);
  [DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr h,IntPtr region,bool redraw);
  void Crop(Rectangle visible,RECT actual){
   var area=Rectangle.Intersect(visible,Rectangle.FromLTRB(actual.x,actual.y,actual.r,actual.b));
   area.Offset(-actual.x,-actual.y);
   bool full=area.X==0&&area.Y==0&&area.Width==actual.r-actual.x&&area.Height==actual.b-actual.y;
   if(full&&!clip.HasValue||clip==area)return;
   IntPtr region=full?IntPtr.Zero:CreateRectRgn(area.Left,area.Top,area.Right,area.Bottom);
   if(SetWindowRgn(child,region,true)!=0)clip=full?(Rectangle?)null:area;
   else if(region!=IntPtr.Zero)DeleteObject(region);
  }
  public void AlignHarness(){
   if(app.arranging||aligning)return;
   aligning=true;
   try{PositionHarness();}finally{aligning=false;}
  }
  void PositionHarness(){
   if(child==IntPtr.Zero||IsDisposed)return;
   if(!IsWindow(child)||GetParent(child)!=app.Handle){Detach();return;}
   if(app.WindowState==FormWindowState.Minimized)return;
   if(IsIconic(child)){Detach();return;}
   Rectangle target=host.RectangleToScreen(host.ClientRectangle);
   Rectangle r=Rectangle.Intersect(target,app.field.RectangleToScreen(app.field.ClientRectangle));
   if(!Visible||r.Width<100||r.Height<60){
    if(!hidden){hidden=true;ShowWindow(child,0);}
    return;
   }
   if(hidden){hidden=false;ShowWindow(child,4);}
   if(!IsWindowVisible(child)){Detach();return;}
   RECT now;
   if(IsZoomed(child))ShowWindow(child,9);
   if(!GetWindowRect(child,out now))return;
   // Keep the outer tile fixed. Scroll only the portion of Harness that cannot shrink.
   for(int pass=0;pass<3;pass++){
    int sw=SystemInformation.VerticalScrollBarWidth,sh=SystemInformation.HorizontalScrollBarHeight;
    int w=target.Width,h=target.Height;
    for(int j=0;j<2;j++){
     w=target.Width-(nativeMin.Height>h?sw:0);
     h=target.Height-(nativeMin.Width>w?sh:0);
    }
    int width=Math.Max(w,nativeMin.Width),height=Math.Max(h,nativeMin.Height);
    across.Bounds=new Rectangle(0,h,w,sh);down.Bounds=new Rectangle(w,0,sw,h);
    Range(across,width,w,false);Range(down,height,h,true);
    int x=target.Left-across.Value,y=target.Top-down.Value;
    if(now.x!=x||now.y!=y||now.r!=x+width||now.b!=y+height){
     // SWP_NOSENDCHANGING keeps the desktop minimum from expanding a dashboard tile.
     SetWindowPos(child,IntPtr.Zero,x,y,width,height,0x434);
     if(!GetWindowRect(child,out now))return;
    }
    Crop(Rectangle.Intersect(r,new Rectangle(target.Location,new Size(w,h))),now);
    if(now.r-now.x<=width&&now.b-now.y<=height)break;
    if(now.r-now.x>width)nativeMin.Width=now.r-now.x;
    if(now.b-now.y>height)nativeMin.Height=now.b-now.y;
   }
  }
  [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int index);
  [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int index,int value);
  [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
  void Attach(IntPtr h){
   if(!IsWindow(h)||GetParent(h)!=IntPtr.Zero)throw new Exception("Harness is already docked or unavailable.");
   maximized=IsZoomed(h);
   if(maximized||IsIconic(h))ShowWindow(h,9);
   GetWindowRect(h,out original);
   oldStyle=GetWindowLong(h,-16);
   child=h;
   hidden=false;
   SetOwner(h,-8,app.Handle);
   if(GetParent(h)!=app.Handle||IsChild(app.Handle,h)){child=IntPtr.Zero;throw new Exception("Windows could not dock Harness.");}
   SetWindowLong(h,-16,oldStyle & ~0x00CF0000);
   savedRegion=CreateRectRgn(0,0,0,0);
   if(GetWindowRgn(h,savedRegion)==0){DeleteObject(savedRegion);savedRegion=IntPtr.Zero;}
   release.Visible=true;release.BringToFront();
   RefreshTarget();watch.Start();Fit();SetForegroundWindow(h);
  }
  public void Detach(){
   watch.Stop();
   IntPtr h=child;
   child=IntPtr.Zero;
   nativeMin=Size.Empty;
   across.Visible=down.Visible=false;
   across.Value=down.Value=0;
   if(IsWindow(h)&&SetWindowRgn(h,savedRegion,true)!=0)savedRegion=IntPtr.Zero;
   if(savedRegion!=IntPtr.Zero){DeleteObject(savedRegion);savedRegion=IntPtr.Zero;}
   clip=null;
   if(h!=IntPtr.Zero&&IsWindow(h)){
    if(GetParent(h)==app.Handle)SetOwner(h,-8,IntPtr.Zero);
    if(hidden)ShowWindow(h,4);
    hidden=false;
    SetWindowLong(h,-16,oldStyle);
    SetWindowPos(h,IntPtr.Zero,original.x,original.y,original.r-original.x,original.b-original.y,0x34);
    if(maximized)ShowWindow(h,3);
   }
   release.Visible=false;RefreshTarget();Fit();
  }
  public IntPtr sample;
  async void Harness(){
   if(pending||child!=IntPtr.Zero||IsDisposed)return;
   pending=true;
   try{
    if(app.test){Attach(sample);return;}
    foreach(var other in app.views)if(other.child!=IntPtr.Zero){
     if(app.solo!=null&&app.solo!=other){app.solo=null;app.Arrange();}SetForegroundWindow(other.child);return;
    }
    string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\DeepSeek Harness\DeepSeek Harness.exe");
    if(!File.Exists(exe))throw new Exception("DeepSeek Harness was not found in LocalAppData\\Programs.");
    title.Text="Opening DeepSeek Harness…";
    for(int i=0;i<100;i++){
     if(IsDisposed||web.Source!="about:blank")return;
     foreach(var p in System.Diagnostics.Process.GetProcessesByName("DeepSeek Harness")){
      using(p){
       IntPtr h;
       try{
        h=p.MainWindowHandle;
        if(h==IntPtr.Zero||!String.Equals(p.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase))continue;
       }catch{continue;}
       Attach(h);return;
      }
     }
     if(i==0)System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false}).Dispose();
     await Task.Delay(250);
    }
    throw new Exception("No available Harness window. Restore it from the taskbar and try again.");
   }catch(Exception ex){if(!IsDisposed){title.Text=ex.Message;app.tips.SetToolTip(title,ex.Message);}}
   finally{pending=false;}
  }
  void Fit(){
   if(c==null||IsDisposed)return;
   c.Bounds=host.ClientRectangle;c.IsVisible=Visible&&child==IntPtr.Zero;
   if(child!=IntPtr.Zero){
    title.Text="DeepSeek Harness";
    AlignHarness();
   }else if(release!=null&&title.Text=="DeepSeek Harness")Sync();
  }
  [StructLayout(LayoutKind.Sequential)]struct ThreadInfo{
   public int size,flags;
   public IntPtr active,focus,capture,menu,move,caret;
   public RECT rect;
  }
  [DllImport("user32.dll")]static extern bool GetGUIThreadInfo(uint thread,ref ThreadInfo info);
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
  [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int msg,IntPtr key,IntPtr data);
  async Task VerifyInput(System.Diagnostics.Process p,string expected){
   SetForegroundWindow(sample);
   uint pid;
   uint tid=GetWindowThreadProcessId(sample,out pid);
   if(pid!=p.Id)throw new Exception("Unexpected test process");
   var info=new ThreadInfo{size=Marshal.SizeOf(typeof(ThreadInfo))};
   for(int i=0;i<30;i++){
    await Task.Delay(60);
    if(GetGUIThreadInfo(tid,ref info)&&info.active==sample&&IsChild(sample,info.focus))break;
   }
   if(info.active!=sample||!IsChild(sample,info.focus))throw new Exception("Test input did not receive focus");
   PostMessage(info.focus,256,(IntPtr)65,(IntPtr)0x001e0001);
   PostMessage(info.focus,257,(IntPtr)65,(IntPtr)unchecked((int)0xc01e0001));
   for(int i=0;i<30;i++){
    await Task.Delay(50);p.Refresh();
    if(p.MainWindowTitle.ToLowerInvariant()==expected)return;
    if(ReadTestTitle(sample).ToLowerInvariant()==expected)return;
   }
   throw new Exception("Typing failed "+expected+" got "+ReadTestTitle(sample));
  }
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,System.Text.StringBuilder text,int size);
  string ReadTestTitle(IntPtr h){
   var buf=new System.Text.StringBuilder(32);GetWindowText(h,buf,32);return buf.ToString();
  }
  public async Task TestDock(){
   using(var p=System.Diagnostics.Process.Start(Application.ExecutablePath,"--input-test-window")){
    try{
     for(int i=0;i<50;i++){await Task.Delay(80);p.Refresh();sample=p.MainWindowHandle;if(sample!=IntPtr.Zero)break;}
     if(sample==IntPtr.Zero)throw new Exception("Test window missing");
     var before=app.views.Select(v=>v.Bounds).ToArray();
     await web.ExecuteScriptAsync("document.getElementById('harness').click()");
     for(int i=0;i<30&&child==IntPtr.Zero;i++)await Task.Delay(50);
     if(GetParent(sample)!=app.Handle||IsChild(app.Handle,sample)||c.IsVisible)throw new Exception("Dock failed: "+title.Text);
     await Task.Delay(300);
     RECT actual;
     GetWindowRect(sample,out actual);
     if(!before.SequenceEqual(app.views.Select(v=>v.Bounds)))throw new Exception("Grid changed");
     if(clip.HasValue||down.Visible||across.Visible||host.RectangleToScreen(host.ClientRectangle)!=Rectangle.FromLTRB(actual.x,actual.y,actual.r,actual.b))throw new Exception("Pane mismatch");
     await VerifyInput(p,"a");
     app.Activate();focus.PerformClick();
     if(clip.HasValue)throw new Exception("Focus should fit");
     focus.PerformClick();
     await VerifyInput(p,"aa");
     var roomy=app.Size;
     app.Size=new Size(980,580);
     await Task.Delay(300);
     AlignHarness();
     GetWindowRect(sample,out actual);if(host.RectangleToScreen(host.ClientRectangle)!=Rectangle.FromLTRB(actual.x,actual.y,actual.r,actual.b))throw new Exception("Small pane mismatch");
     app.Size=roomy;
     await Task.Delay(300);
     AlignHarness();
     if(!before.SequenceEqual(app.views.Select(v=>v.Bounds)))throw new Exception("Resize changed grid");
     release.PerformClick();
     if(GetParent(sample)!=IntPtr.Zero||!c.IsVisible)throw new Exception("Release failed");
    }finally{Detach();if(!p.HasExited){p.Refresh();p.CloseMainWindow();}}
   }
  }
  void Home(){if(web!=null)web.NavigateToString(start);}
  void Sync(){
   if(web==null)return;
   bool local=web.Source=="about:blank";
   address.Text=local?"":web.Source;
   address.SelectionStart=0;
   title.Text=local?"Launchpad":web.DocumentTitle;
   back.Enabled=web.CanGoBack;next.Enabled=web.CanGoForward;
  }
  void Go(){
   if(web==null)return;
   string t=address.Text.Trim();
   if(t==""){Home();return;}
   Uri u;
   if(!Uri.TryCreate(t.Contains("://")?t:"https://"+t,UriKind.Absolute,out u)||(u.Scheme!="https"&&u.Scheme!="http")){
    title.Text="Enter an HTTP or HTTPS address";return;
   }
   web.Navigate(u.AbsoluteUri);
   c.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
  }
  bool loading;
  public async void Start(string url){
   loading=true;
   try{
    var controller=await app.engine.CreateCoreWebView2ControllerAsync(host.Handle);
    if(IsDisposed){controller.Close();return;}
    c=controller;web=c.CoreWebView2;address.Enabled=true;Fit();
    web.WebMessageReceived+=(s,e)=>{
     if(e.Source=="about:blank"&&web.Source=="about:blank"&&e.WebMessageAsJson=="\""+token+"\"")BeginInvoke(new Action(Harness));
    };
    web.HistoryChanged+=(s,e)=>Sync();
    web.SourceChanged+=(s,e)=>{Sync();RefreshTarget();};
    web.DocumentTitleChanged+=(s,e)=>{if(!address.Focused)Sync();};
    web.NavigationCompleted+=(s,e)=>{if(!address.Focused)Sync();if(!e.IsSuccess)title.Text=e.WebErrorStatus.ToString();};
    web.NewWindowRequested+=(s,e)=>{
     if(e.IsUserInitiated&&(e.Uri.StartsWith("https://")||e.Uri.StartsWith("http://"))){e.Handled=true;app.Add(e.Uri);}
    };
    c.AcceleratorKeyPressed+=(s,e)=>{
     if(e.KeyEventKind==CoreWebView2KeyEventKind.KeyDown&&e.VirtualKey==76&&Control.ModifierKeys==Keys.Control){
      e.Handled=true;BeginInvoke(new Action(()=>address.Focus()));
     }
    };
    if(url==null)Home();else web.Navigate(url);
   }catch(Exception ex){if(!IsDisposed){title.Text=app.test?ex.ToString():ex.Message;app.tips.SetToolTip(title,ex.ToString());}}
   finally{loading=false;}
  }
  public async Task Check(){
   for(int i=0;i<100;i++){
    await Task.Delay(100);
    if(web!=null&&await web.ExecuteScriptAsync("document.links.length===10 && Array.from(document.links).slice(6).map(a=>a.href).join('|')==='https://muse.ai/|https://www.meta.ai/|https://chat.deepseek.com/|https://higgsfield.ai/'")=="true")return;
   }
   throw new Exception("Launch failed "+title.Text);
  }
  public async Task NavigateTest(){
   string path=Path.Combine(Application.StartupPath,"home.html");
   var done=new TaskCompletionSource<bool>();
   EventHandler<CoreWebView2NavigationCompletedEventArgs> handler=(s,e)=>done.TrySetResult(e.IsSuccess);
   web.NavigationCompleted+=handler;
   try{
    address.Text=new Uri(path).AbsoluteUri;
    web.Navigate(address.Text);
    if(await Task.WhenAny(done.Task,Task.Delay(5000))!=done.Task||!done.Task.Result||!web.CanGoBack)throw new Exception("Navigation failed");
    done=new TaskCompletionSource<bool>();
    back.PerformClick();
    if(await Task.WhenAny(done.Task,Task.Delay(5000))!=done.Task||!done.Task.Result||!web.CanGoForward)throw new Exception("Back failed");
    done=new TaskCompletionSource<bool>();
    next.PerformClick();
    if(await Task.WhenAny(done.Task,Task.Delay(5000))!=done.Task||!done.Task.Result||!web.Source.StartsWith("file:"))throw new Exception("Forward failed");
   }finally{web.NavigationCompleted-=handler;}
  }
  public async Task Input(){
   await web.ExecuteScriptAsync("document.body.innerHTML='<input>'; document.querySelector('input').value='test'");
   await CheckInput();
  }
  public async Task CheckInput(){
   if(await web.ExecuteScriptAsync("document.querySelector('input').value")!="\"test\"")throw new Exception("Input failed");
  }
 }
 async Task TestControl(){
  await Task.WhenAll(views.Select(v=>v.Check()));
  await TestMenu();

  deck.Visible=true;
  for(int i=0;i<6;i++)Add(null);
  await Task.WhenAll(views.Select(v=>v.Check()));
  for(int i=0;i<views.Count;i++)await views[i].SetupFixture(i);
  RefreshTargets();
  master.Toggle();
  if(views.Any(v=>!v.pick.Checked))throw new Exception("Select all");
  master.Toggle();
  if(views.Any(v=>v.pick.Checked))throw new Exception("Clear all");
  master.Toggle();
  if(!master.Checked||!send.Enabled)throw new Exception("Master selection");
  views[6].pick.Checked=false;
  draft.Text="First line 'quoted' & <sample>\r\nSecond line 🚀";
  fill.PerformClick();await Idle();
  foreach(var v in views.Take(5))if(v.status!="Filled")throw new Exception("Fill "+v.pick.Text);
  if(views[5].status!="Draft protected"||views[7].status!="Open a chat")throw new Exception("Protection");
  liveFill.Checked=true;
  draft.AppendText(" more");
  await Task.Delay(850);await Idle();liveFill.Checked=false;
  foreach(var v in views.Take(5))await v.AssertFixture(draft.Text,0);
  send.PerformClick();await Idle();
  foreach(var v in views.Take(4))await v.AssertFixture(draft.Text,1);
  await views[4].AssertFixture(draft.Text,0);
  await views[5].AssertFixture("local draft",0);
  await views[6].AssertFixture("",0);
  if(views[4].status!="Filled • send manually")throw new Exception("Missing button");
  if(views.Take(4).Any(v=>v.pick.Checked))throw new Exception("Duplicate guard");
  await views[2].CheckBlock();
  await views[0].TestNative();
  var extra=Add(null);await extra.Check();Drop(extra);
  deck.Visible=false;

  File.AppendAllText(report,"\nPASS Sign in detection, Control pane, native test editor, 8 local fixtures, live edit, multiline Unicode, selective send, existing draft, missing editor and button, duplicate guard");
 }
 async Task Idle(){
  for(int i=0;i<100&&busy;i++)await Task.Delay(50);
  if(busy)throw new Exception("Control timeout");
 }
 async Task TestMenu(){
  await Task.WhenAll(views.Select(v=>v.Check()));
  for(int i=0;i<30;i++){
   int choice=(i+1)%3;
   layout.PerformClick();
   if(!layoutMenu.Visible||layoutMenu.IsDisposed)throw new Exception("Menu did not reopen");
   layoutMenu.Items[choice].PerformClick();
   if(layoutMenu.Visible)layoutMenu.Close(ToolStripDropDownCloseReason.ItemClicked);
   await Task.Delay(20);
   if(mode!=choice||layoutMenu.IsDisposed||views[0].Bounds.IntersectsWith(views[1].Bounds))throw new Exception("Layout switch failed");
   if(choice==2?views[0].Top==views[1].Top:views[0].Left==views[1].Left)throw new Exception("Wrong arrangement");
  }
  layout.PerformClick();layoutMenu.Close();
  File.WriteAllText(report,"PASS 30 layout menu selections, reopening and dismissal");
 }
 async Task Test(){
  await views[0].Check();await views[1].Check();
  var savedSize=Size;
  Size=new Size(1500,1100);
  var extras=new[]{Add(null),Add(null),Add(null)};
  await Task.WhenAll(extras.Select(v=>v.Check()));
  await views[1].TestDock();
  foreach(var extra in extras)Drop(extra);
  Size=savedSize;
  await views[0].NavigateTest();await views[0].Input();await views[1].Check();
  var third=Add(null);await third.Check();
  for(mode=0;mode<3;mode++){Arrange();if(views[0].Bounds.IntersectsWith(views[1].Bounds))throw new Exception("Overlap");}
  mode=0;third.focus.PerformClick();if(views[0].Visible)throw new Exception("Focus");
  third.focus.PerformClick();Drop(third);await views[1].Check();
  for(int i=0;i<6;i++)add.PerformClick();
  await Task.WhenAll(views.Skip(1).Select(v=>v.Check()));
  if(views.Count!=8 || modes.Length!=3 || views.Select(v=>v.Top).Distinct().Count()!=3)throw new Exception("Original grid");
  foreach(var v in views)if(!v.Visible||views.Any(other=>other!=v&&other.Bounds.IntersectsWith(v.Bounds)))throw new Exception("Grid fit");
  await views[0].CheckInput();
  File.WriteAllText(report,"PASS unchanged five-pane bounds, direct fit and restore, Harness button, cross-process keyboard focus and typing before and after resizing, release, 10 web shortcuts including Muse AI, Meta AI, DeepSeek and Higgsfield URLs, eight manual views in original grid, page preservation, navigation history, DOM isolation, layouts, focus, add and close");
 }
}
