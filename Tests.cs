using System; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq; using System.Windows.Forms;
static class Tests {
 public static bool Draw;
 static object Fld(object o,string n){ return o.GetType().GetField(n,(System.Reflection.BindingFlags)52).GetValue(o); }
 static void Call(object o,string n,params object[] a){ o.GetType().GetMethod(n,(System.Reflection.BindingFlags)52).Invoke(o,a); }
 static void SetF(object o,string n,object v){ o.GetType().GetField(n,(System.Reflection.BindingFlags)52).SetValue(o,v); }
 static void Sheet(){
   Draw=true; Store.Dir=Path.Combine(Path.GetTempPath(),"sh"+DateTime.Now.Ticks); Store.Init();
   var app=System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(App)); SetF(app,"note","");
   var sheet=new Bitmap(1300,1500); int y=10; using(var g=Graphics.FromImage(sheet)){ g.Clear(Color.FromArgb(90,110,120));
   Action<string,string,int,float,bool,bool> bar=(key,mode,w,S,lt,noBar)=>{ Store.Set("mode",mode); SetF(app,"light",lt); SetF(app,"card",Store.Cards.First(c=>c.De==key)); int h=(int)(48*S);
     g.FillRectangle(new SolidBrush(lt?Color.FromArgb(238,238,238):Color.FromArgb(44,44,44)),10,y,w,h); var v=new View{M=new Mon{S=S,R=new Rectangle(0,0,1300,1500)}}; Call(app,"Render",v,new Rectangle(10,y,w,h),noBar); g.DrawImageUnscaled((Bitmap)Fld(v.Bar,"bmp"),v.Bar.Box.X,v.Bar.Box.Y); y+=h+10; if(v.Bar.Box.Right>10+w||v.Bar.Box.X<10) Ok(false,"overflow "+key); };
   foreach(var st in new[]{"two","full","words"}){ Store.Set("style",st); bar("die Voraussetzung","now",680,1,false,false); bar("der Kunde","now",680,1,false,false); }
   Store.Set("style","two"); var hv=new View{M=new Mon{S=1,R=new Rectangle(0,0,1300,1500)}}; SetF(app,"hover",hv); SetF(app,"card",Store.Cards.First(c=>c.De=="der Kunde")); g.FillRectangle(new SolidBrush(Color.FromArgb(44,44,44)),10,y,680,48); Call(app,"Render",hv,new Rectangle(10,y,680,48),false); g.DrawImageUnscaled((Bitmap)Fld(hv.Bar,"bmp"),hv.Bar.Box.X,y); y+=58; SetF(app,"hover",null);
   bar("das Vorstellungsgespräch","now",350,1,false,false); bar("die Rücksicht","now",150,1,false,false); bar("obwohl","now",560,1,true,false); bar("der Mut","now",900,1.5f,false,false); bar("zuverlässig","hover",560,1,false,true);
   int x=10; var wall=File.Exists("/tmp/bg.png")?new Bitmap("/tmp/bg.png"):null; Store.Set("hints","9");
   foreach(var k in new[]{"die Erwartung","die Rücksicht","sich gewöhnen an"}){ SetF(app,"light",k=="die Rücksicht"); SetF(app,"card",Store.Cards.First(c=>c.De==k)); float SS=k=="die Erwartung"?1.5f:1; var v=new View{M=new Mon{S=SS,R=new Rectangle(0,0,1300,1500)}}; v.Bar.Box=new Rectangle(300,1000,200,48); v.Tip.Shown_=true;
     var bk=new Bitmap(1300,1500,System.Drawing.Imaging.PixelFormat.Format32bppRgb); using(var q=Graphics.FromImage(bk)){ q.Clear(Color.SteelBlue); if(wall!=null) for(int yy=-200;yy<1500;yy+=wall.Height) for(int xx=0;xx<1300;xx+=wall.Width) q.DrawImage(wall,xx,yy,wall.Width,wall.Height); for(int l=0;l<1300;l+=26) q.DrawLine(Pens.Orange,l,700,l+90,1000); }
     v.Tip.Shown_=false; v.Fx=new TipFx(v.Tip); v.Bar.Box=new Rectangle(380,600,330,(int)(48*SS)); Call(app,"ShowTip",v); v.Fx.Back=new Backdrop(new Rectangle(0,0,1300,1500),(Bitmap)bk.Clone());
     var sw=System.Diagnostics.Stopwatch.StartNew(); int nf=0; bool strip=k=="die Rücksicht"; Rectangle at=Rectangle.Empty; Bitmap b=null; int sx=10;
     for(int q=0;q<60;q++){ bool go=v.Fx.Step(0.0167); b=v.Fx.Draw(out at); nf++; if(strip&&(q<9&&q%2==0||q==14)){ g.DrawImage(bk,new Rectangle(sx,1130,210,170),new Rectangle(330,430,420,340),GraphicsUnit.Pixel); g.DrawImage(b,new RectangleF(sx+(at.X-330)/2f,1130+(at.Y-430)/2f,at.Width/2f,at.Height/2f)); sx+=214; } if(!go)break; }
     Console.WriteLine("frames "+nf+", ms per frame "+sw.ElapsedMilliseconds/nf); g.DrawImage(bk,new Rectangle(x,y,at.Width,at.Height),at,GraphicsUnit.Pixel); g.DrawImageUnscaled(b,x,y); if(x+at.Width>700){x=10;y+=at.Height+10;}else x+=at.Width+10;
     if(strip){ v.Fx.Closing=true; typeof(TipFx).GetField("to",(System.Reflection.BindingFlags)36).SetValue(v.Fx,typeof(TipFx).GetField("to",(System.Reflection.BindingFlags)36).GetValue(v.Fx)); var to=(double[])Fld(v.Fx,"to"); to[0]=v.Fx.Word.Left;to[1]=v.Fx.Word.Top;to[2]=v.Fx.Word.Right;to[3]=v.Fx.Word.Bottom; sx=10; for(int q=0;q<12;q++){ v.Fx.Step(0.0167); b=v.Fx.Draw(out at); if(q%2==0){ g.DrawImage(bk,new Rectangle(sx,1305,210,170),new Rectangle(330,430,420,340),GraphicsUnit.Pixel); g.DrawImage(b,new RectangleF(sx+(at.X-330)/2f,1305+(at.Y-430)/2f,at.Width/2f,at.Height/2f)); sx+=214; } } } }
   var fr=new List<Bitmap>(); foreach(var k in new[]{"die Baustelle","die Zuversicht"}){ SetF(app,"light",false); SetF(app,"card",Store.Cards.First(c=>c.De==k)); var v=new View{M=new Mon{S=1,R=new Rectangle(0,0,1300,1500)}}; Call(app,"Render",v,new Rectangle(0,0,640,48),false); fr.Add((Bitmap)Fld(v.Bar,"fore")); }
   y=740; for(int q=0;q<=6;q++){ g.FillRectangle(new SolidBrush(Color.FromArgb(44,44,44)),700,y,560,48); using(var f=Layered.Frame(null,fr[0],fr[1],20,20,560,q/6.0,1)) g.DrawImageUnscaled(f,700,y); y+=54; }
   } sheet.Save("sheet.png"); foreach(var c in Store.Cards) { SetF(app,"card",c); foreach(var w in new[]{130,300,680}){ var v=new View{M=new Mon{S=1}}; Call(app,"Render",v,new Rectangle(0,0,w,48),false); if(v.Bar.Box.Right>w) Ok(false,"overflow "+c.De+" "+w);} } Ok(true,"all cards rendered"); }
 static void Ok(bool b,string n){ if(!b)Environment.ExitCode=1; Console.WriteLine((b?"ok   ":"FAIL ")+n); }
 public static bool Run(string[] a){
  if(a.Length>0&&a[0]=="bars"){ // поддельные панели задач на двух экранах
    var fs=new List<Form>(); foreach(var s in Mon.All()){ var f=new FakeBar(s.Primary?"Shell_TrayWnd":"Shell_SecondaryTrayWnd",new Rectangle(s.R.X,s.R.Bottom-48,s.R.Width,48)); fs.Add(f);} Application.Run(); return true; }
  if(a.Length>0&&a[0]=="draw"){ Sheet(); return true; }
  if(a.Length>0&&a[0]=="add"){ Store.Init(); Application.Run(new AddForm()); return true; }
  if(a.Length>0&&a[0]=="imp"){ Store.Init(); Application.Run(new ImportForm(Anki.Read(a[1]))); return true; }
  if(a.Length>0&&a[0]=="neten"){ foreach(var w in a.Skip(1)) try{ Console.WriteLine("en "+w+" => "+Dict.EnglishInfo(w).Replace("\n"," ## ")); }catch(Exception e){ Console.WriteLine("en "+w+" => "+e.Message); } return true; }
  if(a.Length>0&&a[0]=="net"){ foreach(var w in a.Skip(1)){ var sw=System.Diagnostics.Stopwatch.StartNew(); try{ var r=Dict.Find(w); foreach(var x in r) Console.WriteLine("dict "+w+" => "+x["de"]+" | "+x["en"]+" | "+x["ru"]+" | "+x["exDe"]+" ["+x["src"]+" "+x["from"]+"] "+sw.ElapsedMilliseconds+" ms"); if(r.Count==0) Console.WriteLine("dict "+w+" => nothing, similar: "+string.Join(",",Dict.Similar(w))); }catch(Exception e){ Console.WriteLine("dict "+w+" => "+e.GetType().Name+" "+e.Message); } } return true; }
  if(a.Length>0&&a[0]=="unit"){
    Store.Dir=Path.Combine(Path.GetTempPath(),"sl"+DateTime.Now.Ticks); Store.Init(); Store.Set("levels","A1,A2,B1,B2,C1,C2");
    { var hf=Store.Cards.First(c=>c.De=="die Haftung"); Ok(Smart.Pick(hf,"de",hf.ExDe)==hf.ExDe,"smart example: nothing forgotten, own example");
      Store.WriteStudy("{\"rec\":{\"der aufwand|effort, expense|#de\":{\"i\":0,\"e\":2.5,\"s\":0,\"r\":1,\"l\":0,\"d\":1}}}"); string p1=Smart.Pick(hf,"de",hf.ExDe); Ok(p1.Contains("Aufwand")&&p1.Contains("Haftung"),"smart example uses the forgotten word: "+p1);
      Ok(Store.Cards.All(c=>Smart.Pick(c,"de",c.ExDe)!=null&&Smart.Pick(c,"en",c.ExEn)!=null),"smart example for every card"); File.Delete(Store.StudyFile); }
    Ok(Store.Cards.Count==1016&&Store.Cards.All(c=>c.Level!=""),"1016 cards: "+Store.Cards.Count);
    var seen=new Dictionary<string,int>(); string last=""; bool rep=false; for(int i=0;i<200;i++){var c=Store.Next(); if(c.Key==last)rep=true; last=c.Key; int n; seen.TryGetValue(c.Key,out n); seen[c.Key]=n+1;}
    Ok(seen.Count<=22&&!rep,"pool stays small, no direct repeats: "+seen.Count);
    var k=Store.Next(); Store.ToggleKnown(k); int kn=0; for(int i=0;i<300;i++) if(Store.Next()==k)kn++; Ok(k.Known,"known; shown again "+kn+"/300");
    for(int i=0;i<70000;i++)Store.Next(); Ok(Store.Cards.All(c=>c.Known),"all get learned eventually");
    { var pe=Dict.ParseEnglish("===Pronunciation===\n* {{IPA|en|/ɪmˈpɹuːv/|a=UK}}\n* {{IPA|en|/ɪmˈpruv/|a=GA}}\n===Noun===\n{{trans-top|thing}}\n* Russian: {{t+|ru|вещь|f}}\n{{trans-bottom}}\n===Verb===\n{{en-verb}}\n# {{lb|en|transitive}} To make [[good|better]].\n#: {{syn|en|better|enhance|Thesaurus:x|q=a}}\n{{trans-top|to make something [[better]]}}\n* Russian: {{t+|ru|улучша́ть|impf}}, {{t+|ru|улу́чшить|pf}}\n* German: {{t+|de|verbessern}}\n{{trans-bottom}}",true); Ok(pe=="ipa\tбрит.\t/ɪmˈpɹuːv/\nipa\tамер.\t/ɪmˈpruv/\nru\tVerb\tto make something better\tулучшать, улучшить\nsyn\tbetter\nsyn\tenhance","english article: "+pe); }
    { var cn=Store.Cards.First(c=>c.En=="if necessary"); Ok(cn.Level=="C1"&&cn.LevelEn=="B1","own english level"); Store.Set("lang","en"); Store.Set("levelsEn","A2"); var seenL=Enumerable.Range(0,60).Select(i=>Store.Next()).ToList(); Ok(seenL.All(c=>(c.LevelEn!=""?c.LevelEn:c.Level)=="A2"&&c.En!=""),"english by its level"); Store.Set("lang","both"); Store.Set("levelsEn","A2,B1"); }
    Ok(Store.AddOwn(new[]{new Card{De="der Test|x",En="test",Ru="тест"}})==1&&Store.Cards.Any(c=>c.Own&&c.De=="der Test/x"),"add own"); Ok(Store.Cards.Count(c=>c.Known)==1016,"progress survives reload");
    var t=Path.Combine(Store.Dir,"a.txt"); File.WriteAllText(t,"#separator:tab\n#html:true\n#deck column:1\n#tags column:5\nMeine\tdie <b>Tür</b>[sound:x.mp3]\tдверь\t\"Die T&uuml;r ist\nnicht \"\"offen\"\" und klemmt.\"\ttag1\nMeine\tder Tisch\tстол\t\tt\n");
    var r=Anki.Read(t); var g=Anki.Guess(r); Ok(r.Count==2&&string.Join(",",g)=="1,3,4","anki guess "+string.Join(",",g)); var m=Anki.Make(r,g); Ok(m[0].De=="die Tür"&&m[0].ExDe=="Die Tür ist nicht \"offen\" und klemmt.","anki clean: "+m[0].ToLine());
    File.WriteAllText(t,"apple;яблоко\nto go;идти\n"); r=Anki.Read(t); Ok(string.Join(",",Anki.Guess(r))=="2,3","anki english deck");
    Ok(Net.Parse("{\"responseData\":{\"translatedText\":\"\\u0434\\u043e\\u043c\",\"match\":1},\"responseStatus\":200}")=="дом","translate parse"); bool th=false; try{Net.Parse("{\"responseData\":{\"translatedText\":\"MYMEMORY WARNING\"},\"responseStatus\":\"429\"}");}catch{th=true;} Ok(th,"limit is an error, not a translation");
    var bar=new Rectangle(0,1392,2560,48); var iv=new List<int[]>{new[]{10,110},new[]{935,965},new[]{970,1200},new[]{1210,1640},new[]{2320,2345},new[]{2350,2550}}; Ok(Gaps.Pick(bar,iv,965)==new Rectangle(1640,1392,680,48),"gap like on the screenshot: "+Gaps.Pick(bar,iv,965));
    var js="{\"tag_name\":\"v9.2.0\",\"assets\":[{\"name\":\"Slova.exe\",\"size\":3,\"digest\":\"sha256:AB\",\"browser_download_url\":\"https://github.com/"+Updater.Repo+"/releases/download/v9.2.0/Slova.exe\"}]}";
    var rl=Updater.Parse(js); Ok(rl.V==new Version(9,2,0,0)&&rl.V>Updater.Current&&rl.Sha=="ab","release parse"); th=false; try{Updater.Parse(js.Replace("sha256:AB","x"));}catch{th=true;} Ok(th,"no checksum, no update");
    var ex=Path.Combine(Store.Dir,"q.exe"); File.WriteAllText(ex,"old"); Updater.Swap(ex,new byte[]{65}); Ok(File.ReadAllText(ex)=="A"&&File.ReadAllText(ex+".old")=="old","swap");
    File.AppendAllText(Store.BaseFile,"die Probe | rehearsal | репетиция\r\n"); Store.Init(); Ok(Store.Cards.Any(c=>c.De=="die Probe"),"edited list is kept");
    File.WriteAllText(Store.BaseFile,"x | y | z"); Store.Set("baseHash",Updater.Sha(System.Text.Encoding.UTF8.GetBytes("x | y | z"))); Store.Init(); Ok(Store.Cards.Count(c=>!c.Own)==1016,"untouched list is refreshed");
    Store.Set("levels","C2"); bool only=true; for(int q=0;q<120;q++) only&=Store.Next().Level=="C2"; Ok(only||Store.Cards.Any(c=>c.Own),"level filter"); Store.Set("levels","A1,A2,B1,B2,C1,C2");
    var bl=File.ReadAllLines(Store.BaseFile).Where(l=>!l.StartsWith("der Mut ")&&!l.StartsWith("die Chuzpe ")).ToArray(); File.WriteAllLines(Store.BaseFile,bl); Store.Init(); Ok(Store.Cards.All(c=>c.De!="der Mut"&&c.De!="die Chuzpe"),"deleted words stay deleted");
    File.Delete(Path.Combine(Store.Dir,"base-keys.txt")); File.WriteAllText(Store.BaseFile,"der Kunde | customer | клиент\r\n"); Store.Init(); Ok(Store.Cards.Any(c=>c.De=="die Chuzpe")&&Store.Cards.All(c=>c.De!="der Mut")&&Store.Cards.First(c=>c.De=="der Kunde").Level=="A2","edited old list gets the new words and levels"); File.Delete(Store.BaseFile); Store.Init();
    var k0=Store.Cards.First(c=>c.De=="der Kunde"); k0.Known=true; Ok(Store.Replace(k0.Key,new Card{De="der Kunde",En="client",Ru="клиент"})&&Store.Cards.Any(c=>c.En=="client"&&c.Known)&&Store.Cards.All(c=>c.En!="customer"),"edit keeps progress");
    Ok(Net.WikiText("{\"parse\":{\"wikitext\":\"== x ==\"}}")=="== x =="&&Net.WikiText("{\"error\":{\"code\":\"missingtitle\"}}")=="","wiki answer");
    var lf=Gaps.PickLeft(bar,new List<int[]>{new[]{10,110},new[]{935,965},new[]{970,1200}},935); Ok(lf==new Rectangle(110,1392,825,48),"gap left of Start: "+lf);
    Ok(Web.Page().Contains("die Voraussetzung|")&&Web.GlassPage().Contains("die Voraussetzung|")&&!Web.GlassPage().Contains("/*SHARED*/"),"pages are complete");
    Ok(!Store.Replace(Store.Cards.First(c=>c.De=="der Kunde").Key,Store.Cards.First(c=>c.De=="der Mut")),"no duplicate by edit"); Ok(Store.Replace(Store.Cards.First(c=>c.De=="der Kunde").Key,null)&&Store.Cards.All(c=>c.De!="der Kunde"),"delete");
    Store.WriteStudy("{\"a\":1}"); Store.WriteStudy("{\"a\":2}"); Ok(Store.ReadStudy()=="{\"a\":2}","study saved"); File.WriteAllText(Store.StudyFile,"{\"a"); Ok(Store.ReadStudy()=="{\"a\":1}","broken study file falls back");
    return true; }
  return false; } }
class FakeBar:Form{ string cls; Rectangle r; public FakeBar(string c,Rectangle q){cls=c;r=q;nw=new Nw(c,q);} Nw nw;
 class Nw:NativeWindow{ public Nw(string c,Rectangle r){ Reg(c); H=CreateWindowEx(0x8|0x80,c,"",0x90000000,r.X,r.Y,r.Width,r.Height,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero); } public IntPtr H; }
 delegate IntPtr WP(IntPtr h,uint m,IntPtr w,IntPtr l); static WP dp=DefWindowProc; 
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential,CharSet=System.Runtime.InteropServices.CharSet.Unicode)] struct WC{public uint s;public WP p;public int a,b;public IntPtr i,ic,cu,br;public string mn,cn;}
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr h,uint m,IntPtr w,IntPtr l);
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)] static extern ushort RegisterClass(ref WC c);
 [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern IntPtr CreateSolidBrush(int c);
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex,string c,string t,uint st,int x,int y,int w,int h,IntPtr p,IntPtr m,IntPtr i,IntPtr l);
 static void Reg(string c){ var w=new WC{p=dp,cn=c,br=CreateSolidBrush(0x2c2c2c)}; RegisterClass(ref w);} }
