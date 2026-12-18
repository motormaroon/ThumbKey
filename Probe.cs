using System;
namespace ThumbKey {
class Probe {
 static int Main() {
  var all = HidDevice.OpenM720();
  Console.WriteLine("Interfaces: "+all.Count);
  try {
   foreach(var d in all) {
    Console.WriteLine("Report sizes: "+d.InputLength+"/"+d.OutputLength);
    var m=new HidPlusPlus(d);
    m.Initialize();
    Console.WriteLine("Thumb D0 supported. Diversion: "+m.IsDiverted());
   }
   return all.Count==1 ? 0 : 1;
  } catch(Exception e) {Console.WriteLine(e);return 1;}
  finally {foreach(var d in all)d.Dispose();}
 }
}
}
