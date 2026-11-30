using System.Diagnostics;
using System.Text.RegularExpressions;

var device = args.FirstOrDefault() ?? "emulator-5554";
if (!device.StartsWith("emulator-", StringComparison.Ordinal))
    throw new ArgumentException("Команда призначена лише для Android-емулятора.");
var sdk = Environment.GetEnvironmentVariable("ANDROID_HOME") ?? Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT")
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Android", "android-sdk");
var adb = Path.Combine(sdk,"platform-tools","adb.exe");
if (!File.Exists(adb)) throw new FileNotFoundException("Не знайдено adb.exe. Укажіть ANDROID_HOME.",adb);
async Task<string> Send(params string[] arguments)
{
    var start = new ProcessStartInfo(adb) { UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardError=true, CreateNoWindow=true };
    start.ArgumentList.Add("-s");start.ArgumentList.Add(device);
    foreach(var argument in arguments) start.ArgumentList.Add(argument);
    using var process = Process.Start(start) ?? throw new IOException("Не вдалося запустити adb.");
    var outputTask=process.StandardOutput.ReadToEndAsync();var errorTask=process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();var output=await outputTask;var error=await errorTask;
    if(process.ExitCode!=0 || output.Contains("KO:")) throw new IOException(output+error);
    return output;
}
var before = await Send("emu","sensor","get","acceleration");
var number=@"[-+]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][-+]?\d+)?";
var match=Regex.Match(before,$@"{number}:{number}:{number}");
var original=match.Success?match.Value:"0:9.81:0";
Console.WriteLine("Відкрийте сторінку «Огляди вагонів» під адміністратором. Імітуємо прискорення сенсора...");
try
{
    for(var i=0;i<16;i++)
    {
        await Send("emu","sensor","set","acceleration", i%2==0?"20:20:20":"-20:-20:-20");
        await Task.Delay(80);
    }
}
finally { await Send("emu","sensor","set","acceleration",original); }
Console.WriteLine("Готово. Початкове значення сенсора відновлено. Перевірте форму інциденту в застосунку.");
