using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Net.Http;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;
using Microsoft.Win32;

class Studio:Form {
 const string root=@"D:\model\DoryRuntime", server=root+@"\build\bin\llama-server.exe", gguf=@"D:\model\Dory2-4B-Abliterated-Q8.gguf";
 static string dory="http://127.0.0.1:18089/v1/", ollama="http://127.0.0.1:11434/";
 static string appData=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 static string hermes=appData+@"\hermes\bin\hermes.exe";
 static bool hasDory=File.Exists(server)&&File.Exists(gguf);
 static string models=Environment.GetEnvironmentVariable("OLLAMA_MODELS")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@".ollama\models");
 static string[] tags={"dory","qwen2.5:1.5b","qwen2.5:3b","qwen2.5:7b"};
 static JavaScriptSerializer json=new JavaScriptSerializer();
 static HttpClient local=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(5)};
 static Color ink=Color.FromArgb(24,24,25),yellow=Color.FromArgb(255,223,65),paper=Color.FromArgb(247,247,241);
 ComboBox choice=new ComboBox(); Label status,hardware; TextBox log=new TextBox(){Multiline=true,ScrollBars=ScrollBars.Vertical}; TextBox prompt=new TextBox();Button start,ask,agent,stop;
 Process owned; bool busy; List<object> history=new List<object>();
 [StructLayout(LayoutKind.Sequential)] struct Memory{public uint size,load;public ulong total,free,page,pagefree,virt,virtfree,extra;}
 [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memory m);
 [DllImport("user32.dll")] static extern bool EnumDisplayDevices(string n,uint i,ref Display d,uint f);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Ansi)] struct Display{public int cb;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string title; public int flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string id;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string key;}

 static string gpu(){
 try{
 string path=Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe");
 if(File.Exists(path))using(var proc=Process.Start(new ProcessStartInfo(path,"--query-gpu=name,memory.total,memory.free --format=csv,noheader,nounits"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true})){
 if(proc.WaitForExit(3000)&&proc.ExitCode==0){var a=proc.StandardOutput.ReadLine().Split(',');return a[0]+"  "+a[2].Trim()+" / "+a[1].Trim()+" MiB free";}}
 }catch{}return "";
 }
 static int context(){return mem().free<8589934592UL?4096:16384;}
 static int threads(){return Math.Max(1,Math.Min(8,Environment.ProcessorCount/2));}
 CheckBox hybrid=new CheckBox();
 ProgressBar progress=new ProgressBar();
 bool testing=false;
 static HttpClient remote=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromMinutes(4)};
 static string setting(string name){return Environment.GetEnvironmentVariable("EPICNEXTER_"+name);}
 static Uri target(){
 Uri u;
 if(!Uri.TryCreate(setting("MODAL_URL"),UriKind.Absolute,out u)||u.Scheme!="https"||!u.Host.EndsWith(".modal.run",StringComparison.OrdinalIgnoreCase)||!u.IsDefaultPort||u.UserInfo!=""||u.Query!=""||u.Fragment!=""||u.AbsolutePath.TrimEnd('/')!="/v1")throw new Exception("Set EPICNEXTER_MODAL_URL to your HTTPS Modal /v1 endpoint.");
 return new Uri(u.GetLeftPart(UriPartial.Authority)+"/v1/chat/completions");
 }
 async Task<string> cloud(string q){
 var u=testing?new Uri("https://offline-test.modal.run/v1/chat/completions"):target();
 string file=setting("KEY_FILE"),model=setting("MODEL");
 if(!testing&&(String.IsNullOrEmpty(model)||!File.Exists(file)))throw new Exception("Configure the model and token file first. See README.");
 if(!testing&&MessageBox.Show("Send only this new message to "+u.Host+"? GPU use may cost money even if the request times out. No previous chat will be sent.","Confirm cloud request",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return null;
 using(var req=new HttpRequestMessage(HttpMethod.Post,u)){
 req.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",testing?"dummy":File.ReadAllText(file).Trim());
 req.Content=body(new{model=model??"mock",messages=new[]{new{role="user",content=q}},stream=false,max_tokens=512});
 using(var response=await remote.SendAsync(req)){response.EnsureSuccessStatusCode();dynamic data=json.DeserializeObject(await response.Content.ReadAsStringAsync());string a=data["choices"][0]["message"]["content"];if(String.IsNullOrWhiteSpace(a))throw new Exception("Empty cloud reply");return a;}}
 }
 void capture(int frame){
 Application.DoEvents();using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(0,0,Width,Height));bmp.Save("frame"+frame+".png");}
 }
 static void wait(Task task){while(!task.IsCompleted){Application.DoEvents();System.Threading.Thread.Sleep(10);}task.GetAwaiter().GetResult();}
 void verify(bool live){
 Opacity=0;ShowInTaskbar=false;Show();Application.DoEvents();
 if(live){
 choice.SelectedIndex=0;log.Clear();hardware.Text="Local CPU inference    /    Dory 2.0 4B Q8\r\n4,096 token context    /    Offline demo\r\nHardware identifiers and storage details hidden for this recording.";capture(0);wait(prepare());prompt.Text="What is 17 plus 25? Reply with the number only.";capture(1);
 busy=true;update();status.Text="Generating a reply on this computer...";capture(2);wait(send());busy=false;update();capture(3);
 if(!log.Text.Contains("42"))throw new Exception("Check real inference.");
 File.WriteAllText("result.txt",log.Text);return;}
 if(recommend(4)!=1||recommend(6)!=2||recommend(10)!=3)throw new Exception();
 testing=true;local=new HttpClient(new Mock());remote=new HttpClient(new Mock());
 foreach(int i in new int[]{0,1}){choice.SelectedIndex=i;prompt.Text="Hello";wait(send());if(!log.Text.Contains("mock reply"))throw new Exception("Chat failed");}
 hybrid.Checked=true;prompt.Text="test fallback";wait(send());if(!status.Text.Contains("fallback")||hybrid.Checked)throw new Exception("Fallback failed");
 hybrid.Checked=true;prompt.Text="test cloud";wait(send());if(!log.Text.Contains("remote reply"))throw new Exception("Cloud failed");
 File.WriteAllText("check.txt",hardware.Text+"\r\nPassed local chat, cloud request and simulated HTTP 402 fallback.");
 }
 static Memory mem(){Memory m=new Memory();m.size=(uint)Marshal.SizeOf(m);GlobalMemoryStatusEx(ref m);return m;}
 static int recommend(double free){return free>=9?3:free>=5?2:1;}
 static string scan(){
 var m=mem();var g=new List<string>();for(uint i=0;i<32;i++){Display d=new Display();d.cb=Marshal.SizeOf(d);if(!EnumDisplayDevices(null,i,ref d,0))break;if(!g.Contains(d.title))g.Add(d.title);}
 string cpu=Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString","CPU")).Trim();
 string disks="";foreach(var disk in DriveInfo.GetDrives())try{if(disk.DriveType==DriveType.Fixed&&disk.IsReady)disks+=disk.Name.Substring(0,2)+" "+disk.AvailableFreeSpace/1073741824+" GB free    ";}catch(IOException){}
 string n=gpu();return cpu+"    /    "+Environment.ProcessorCount+" threads\r\n"+(g.Count>0?string.Join(" + ",g)+(n==""?"":"    /    "+n):"Display adapter unavailable")+"\r\n"+(m.free/1073741824d).ToString("0.0")+" GB available of "+(m.total/1073741824d).ToString("0.0")+" GB RAM     "+disks;
 }
 T add<T>(T t,int x,int y,int w,int h,string value) where T:Control{t.SetBounds(x,y,w,h);t.Text=value;Controls.Add(t);return t;}
 Label label(int x,int y,int w,int h,string s,float sz,bool bold){Label l=add(new Label(){UseMnemonic=false},x,y,w,h,s);l.Font=new Font("Segoe UI",sz,bold?FontStyle.Bold:FontStyle.Regular);return l;}
 Button button(int x,int y,int w,string s,Action fn,bool dark){var b=add(new Button(),x,y,w,42,s);b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.BackColor=dark?ink:yellow;b.ForeColor=dark?Color.White:ink;b.Cursor=Cursors.Hand;b.Click+=(o,e)=>fn();return b;}
 string tag{get{return tags[choice.SelectedIndex];}}
 public Studio(){
 Text="EpicNexter AI   /   Local studio";BackColor=paper;ForeColor=ink;Font=new Font("Segoe UI",10);AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(850,650);StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;AutoScroll=true;
 var bar=label(0,0,850,72,"    ///   EpicNexter AI",21,true);bar.BackColor=yellow;bar.TextAlign=ContentAlignment.MiddleLeft;
 var ver=label(620,22,210,30,"FREE    /    STUDIO  0.2",10,true);ver.BackColor=yellow;ver.BringToFront();
 label(28,89,450,24,"01    THIS COMPUTER",10,true);hardware=label(28,118,805,75,scan(),10,false);
 button(699,82,122,"Refresh",()=>hardware.Text=scan(),true);
 label(28,197,500,25,"02    CHOOSE A LOCAL MODEL",10,true);
 add(choice,28,230,302,38,"");choice.DropDownStyle=ComboBoxStyle.DropDownList;choice.Font=new Font("Segoe UI",12);
 choice.Items.AddRange(new object[]{"Dory 2.0  /  Existing CPU setup","Qwen 2.5  /  1.5B · 986 MB","Qwen 2.5  /  3B · 1.9 GB","Qwen 2.5  /  7B · 4.7 GB"});
 start=button(345,224,164,"Set up && start",()=>run("Preparing model...",prepare),true);
 agent=button(518,224,156,"Open Hermes",()=>run("Checking Dory...",launch),false);
 stop=button(683,224,138,"Stop Dory",()=>shutdown(),true);
 status=label(28,276,790,42,"",10,false);
 label(28,331,525,26,"03    CHAT",10,true);
 add(hybrid,215,326,465,30,"Try Modal first   /   fall back locally on failure");
 hybrid.CheckedChanged+=(o,e)=>status.Text=hybrid.Checked?"Cloud asks for approval each time. Start your local model first.":"Local only. Messages stay on this computer.";
 add(progress,28,305,793,6,"");progress.Visible=false;
 button(699,319,122,"Clear",()=>{if(!busy){log.Clear();history.Clear();}},false);
 add(log,28,369,793,184,"");log.BackColor=Color.White;log.BorderStyle=BorderStyle.None;log.ReadOnly=true;log.Font=new Font("Segoe UI",11);
 add(prompt,28,577,648,40,"");prompt.Font=new Font("Segoe UI",14);prompt.MaxLength=4000;
 ask=button(687,573,134,"Send  →",()=>run("Generating a reply...",send),true);AcceptButton=ask;
 choice.SelectedIndexChanged+=(o,e)=>{history.Clear();log.Clear();update();status.Text=tag=="dory"?(hasDory?"Dory detected on D:   /   Start to check the local server.":"Dory files absent. Choose Qwen for a new setup."):"Ollama storage preference   /   "+models;};
 choice.SelectedIndex=hasDory?0:recommend(mem().free/1073741824d);
 log.Text="Choose a model, then select Set up & start.\r\n\r\nSuggested Ollama model based on available RAM: "+tags[recommend(mem().free/1073741824d)]+"\r\nLocal by default. Changing models clears this chat.";
 FormClosing+=(o,e)=>{if(owned!=null&&!owned.HasExited&&MessageBox.Show("Closing stops this Dory server, including any connected Hermes session. Continue?","Exit",MessageBoxButtons.YesNo)!=DialogResult.Yes)e.Cancel=true;else shutdown();};
 }
 void update(){hybrid.Enabled=choice.Enabled=start.Enabled=ask.Enabled=!busy;agent.Enabled=!busy&&tag=="dory"&&File.Exists(hermes);stop.Enabled=!busy&&owned!=null&&!owned.HasExited;stop.BackColor=stop.Enabled?ink:Color.Gainsboro;}
 async void run(string msg,Func<Task> fn){if(busy)return;busy=true;update();status.Text=msg;try{await fn();}catch(Exception ex){status.Text=ex.Message;log.AppendText("\r\n"+ex.Message+"\r\n");}finally{progress.Visible=false;busy=false;update();}}
 void shutdown(){if(owned!=null&&!owned.HasExited)owned.Kill();owned=null;status.Text="Studio’s Dory process stopped.";update();}
 static async Task<bool> available(string url,string name){
 try{using(var cancel=new System.Threading.CancellationTokenSource(2000)){
 string s=await (await local.GetAsync(url,cancel.Token)).EnsureSuccessStatusCode().Content.ReadAsStringAsync();
 dynamic doc=json.DeserializeObject(s);foreach(dynamic entry in doc[name=="dory"?"data":"models"])if((string)entry[name=="dory"?"id":"name"]==name)return true;
 return false;}}catch{return false;}}
 static ProcessStartInfo info(string exe,string args){var p=new ProcessStartInfo(exe,args){UseShellExecute=false,WorkingDirectory=root+@"\work"};var e=p.EnvironmentVariables;e["PATH"]=root+@"\tools\bin;"+e["PATH"];e["TEMP"]=e["TMP"]=root+@"\tmp";e["HERMES_HOME"]=root+@"\profile";e["HERMES_MODEL"]="dory";e["HERMES_INFERENCE_PROVIDER"]="custom";e["OPENAI_BASE_URL"]=dory.TrimEnd('/');e["OPENAI_API_KEY"]="local";return p;}
 async Task prepare(){
 if(tag=="dory"){
 if(!await available(dory+"models",tag)){
 if(!hasDory)throw new Exception("Existing Dory files required. Select Qwen instead.");
 if(owned==null||owned.HasExited){
 if(mem().free<5368709120UL&&MessageBox.Show("Less than 5 GB RAM available. Closing other apps first is recommended. Start anyway?","Memory",MessageBoxButtons.YesNo)!=DialogResult.Yes)throw new Exception("Start cancelled.");
 if(new Uri(dory).Port!=18089)throw new Exception("Test server missing.");
 var p=info(server,"-m \""+gguf+"\" --alias dory --host 127.0.0.1 --port 18089 -ngl 0 -t "+threads()+" -c "+context()+" --flash-attn on --cache-type-k q8_0 --cache-type-v q8_0 --parallel 1 --jinja --reasoning off --no-context-shift --override-kv dory2.num_loops=int:2,dory2.recurrent_kv_cache_mode=str:per_loop");p.CreateNoWindow=true;owned=Process.Start(p);}
 for(int i=0;i<90;i++){if(owned.HasExited)throw new Exception("Dory exited. Check memory and runtime files.");await Task.Delay(1000);if(await available(dory+"models",tag)){status.Text="Dory is ready.";return;}}
 throw new Exception("Still loading. Retry or stop Dory.");}
 }else if(!await available(ollama+"api/tags",tag)){
 bool online=true;try{await local.GetStringAsync(ollama+"api/version");}catch{online=false;}if(!online){
 string exe=appData+@"\Programs\Ollama\ollama.exe";
 if(!File.Exists(exe)){if(MessageBox.Show("Ollama is required. Open the official Windows download page?","Install Ollama",MessageBoxButtons.YesNo)==DialogResult.Yes)Process.Start("https://ollama.com/download/windows");status.Text="Start Ollama after installation and retry.";return;}
 var pi=new ProcessStartInfo(exe,"serve"){UseShellExecute=false,CreateNoWindow=true};pi.EnvironmentVariables["OLLAMA_HOST"]="127.0.0.1:11434";Process.Start(pi);await Task.Delay(2500);await local.GetStringAsync(ollama+"api/version");}
 if(!await available(ollama+"api/tags",tag)){
 if(MessageBox.Show("Download "+choice.Text+" through your local Ollama service? It uses the service’s configured storage.","Confirm download",MessageBoxButtons.YesNo)!=DialogResult.Yes){status.Text="Download cancelled.";return;}
 using(var client=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromHours(2)})
 using(var response=await client.SendAsync(new HttpRequestMessage(HttpMethod.Post,ollama+"api/pull"){Content=body(new{model=tag,stream=true})},HttpCompletionOption.ResponseHeadersRead)){
 response.EnsureSuccessStatusCode();using(var reader=new StreamReader(await response.Content.ReadAsStreamAsync())){string line;while((line=await reader.ReadLineAsync())!=null){var row=json.Deserialize<Dictionary<string,object>>(line);if(row.ContainsKey("total")&&row.ContainsKey("completed")&&Convert.ToDouble(row["total"])>0){progress.Visible=true;progress.Value=(int)Math.Min(100,100*Convert.ToDouble(row["completed"])/Convert.ToDouble(row["total"]));}if(row.ContainsKey("error"))throw new Exception(row["error"].ToString());status.Text=Convert.ToString(row["status"])+(row.ContainsKey("completed")?"   "+Convert.ToInt64(row["completed"])/1048576+" MB":"");}}}
 if(!await available(ollama+"api/tags",tag))throw new Exception("Model not found after download. Retry setup.");}}
 status.Text=tag+" is ready. Enter your message below.";
 }
 static StringContent body(object data){return new StringContent(json.Serialize(data),Encoding.UTF8,"application/json");}
 async Task launch(){if(!File.Exists(root+@"\profile\config.yaml"))throw new Exception("Missing Dory profile.");await prepare();Process.Start(info(hermes,"chat"));status.Text="Hermes launched with your Dory profile. Keep Studio open.";}
 async Task send(){string q=prompt.Text.Trim();if(q==""){status.Text="Enter a message first.";return;}
 bool fallback=false;
 if(hybrid.Checked){
 try{var reply=await cloud(q);if(reply==null){status.Text="Cancelled. No message sent.";return;}
 log.AppendText("\r\n\r\nYou    "+q+"\r\n\r\nModal    "+reply);log.SelectionStart=log.Text.Length;log.ScrollToCaret();if(prompt.Text.Trim()==q)prompt.Clear();status.Text="Cloud reply received. Each cloud prompt is independent.";return;}
 catch(Exception err){hybrid.Checked=false;fallback=true;log.AppendText("\r\nCloud unavailable ("+err.GetType().Name+"). Switching to local.\r\n");}
 if(fallback)await prepare();
 }
 bool d=tag=="dory";if(!await available(d?dory+"models":ollama+"api/tags",tag))throw new Exception("Select Set up & start first.");
 var chat=new List<object>(history);chat.Add(new{role="user",content=q});
 using(var r=await local.PostAsync((d?dory:ollama+"v1/")+"chat/completions",body(new{model=tag,messages=chat,stream=false,max_tokens=512}))){
 r.EnsureSuccessStatusCode();dynamic result=json.DeserializeObject(await r.Content.ReadAsStringAsync());string a=result["choices"][0]["message"]["content"];if(String.IsNullOrWhiteSpace(a))throw new Exception("Empty reply. Try a shorter question.");
 chat.Add(new{role="assistant",content=a});if(chat.Count>8)chat.RemoveRange(0,2);history=chat;log.AppendText((log.TextLength==0?"":"\r\n\r\n")+"You    "+q+"\r\n\r\n"+tag+"    "+a.Replace("\r\n","\n").Replace("\n","\r\n"));log.SelectionStart=log.Text.Length;log.ScrollToCaret();if(prompt.Text.Trim()==q)prompt.Clear();status.Text=fallback?"Local fallback succeeded. Cloud is off.":"Reply received locally.";}}
 class Mock:HttpMessageHandler {
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage m,System.Threading.CancellationToken ct){
 if(m.RequestUri.Host=="offline-test.modal.run"){
 var payload=m.Content.ReadAsStringAsync().Result;if(payload.Contains("Hello")||m.Headers.Authorization==null)throw new Exception("Invalid cloud payload");
 if(payload.Contains("test fallback"))return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.PaymentRequired));
 return Task.FromResult(new HttpResponseMessage{Content=body(new{choices=new[]{new{message=new{content="remote reply"}}}})});}
 string url=m.RequestUri.AbsolutePath;
 if(url.EndsWith("/models"))return Task.FromResult(new HttpResponseMessage{Content=body(new{data=new[]{new{id="dory"}}})});
 if(url.EndsWith("/tags"))return Task.FromResult(new HttpResponseMessage{Content=body(new{models=new[]{new{name=tags[1]}}})});
 if(!url.EndsWith("/chat/completions"))throw new Exception("Unexpected route");
 return Task.FromResult(new HttpResponseMessage{Content=body(new{choices=new[]{new{message=new{content="mock reply"}}}})});
 }}
 static void install(){
 using(var dialog=new FolderBrowserDialog{Description="Choose a folder for EpicNexter. Only the portable app is copied into its own subfolder.",SelectedPath=Directory.Exists(@"D:\")?@"D:\":appData}){
 if(dialog.ShowDialog()!=DialogResult.OK)return;
 try{
 string dest=Path.Combine(dialog.SelectedPath,"EpicNexter AI");
 Directory.CreateDirectory(dest);string app=Path.Combine(dest,"EpicNexter.exe");
 if(File.Exists(app)){MessageBox.Show("A copy already exists. Choose another location.");return;}
 File.Copy(Application.ExecutablePath,app,false);MessageBox.Show("Installed in "+dest+". Open EpicNexter.exe to begin.");Process.Start("explorer.exe","\""+dest+"\"");
 }catch(Exception ex){MessageBox.Show(ex.Message);}
 }}
 [STAThread] static int Main(string[] args){
 Application.EnableVisualStyles();if(args.Length>0&&args[0]=="--install"){install();return 0;}
 bool record=args.Length>0&&args[0]=="--record";if(record)dory="http://127.0.0.1:28217/v1/";
 using(var s=new Studio()){if(record||(args.Length>0&&args[0]=="--check")){try{s.verify(record);return 0;}catch(Exception e){File.WriteAllText("error.txt",e.ToString());return 1;}}Application.Run(s);return 0;}}
}
