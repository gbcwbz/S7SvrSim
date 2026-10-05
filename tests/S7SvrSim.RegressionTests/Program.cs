using FutureTech.Snap7;
using Microsoft.Extensions.Logging.Abstractions;
using S7Svr.Simulator.ViewModels;
using S7SvrSim.Project;
using S7SvrSim.S7Signal;
using S7SvrSim.Services;
using S7SvrSim.Services.S7Blocks;
using S7SvrSim.Services.Project;
using S7SvrSim.Services.Settings;
using S7SvrSim.ViewModels;
using S7SvrSim.ViewModels.Signals;
using Splat;
using System.IO;
using System.Reactive.Subjects;
using System.Xml.Serialization;

var checks = 0;
void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new Exception($"{message}: expected {expected}, actual {actual}");
    checks++;
}
void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { checks++; return; }
    throw new Exception($"Expected {typeof(T).Name}");
}

// Read external PLC bytes, rather than relying only on encoder/decoder round trips.
Equal("ABC", PlcStringCodec.Read(new byte[] { 3, 65, 66, 67 }, 0, PlcModel.S7200Smart), "SMART raw read");
Equal("ABC", PlcStringCodec.Read(new byte[] { 10, 3, 65, 66, 67 }, 0, PlcModel.S71200), "1200 raw read");
Equal("", PlcStringCodec.Read(new byte[] { 0 }, 0, PlcModel.S7200Smart), "SMART empty at end");

foreach (var model in Enum.GetValues<PlcModel>())
{
    var header = model == PlcModel.S7200Smart ? 1 : 2;
    Equal(10 + header, PlcStringCodec.StorageSize(model, 10), "Storage allocation");
    var buffer = Enumerable.Repeat((byte)0xCC, 16).ToArray();
    PlcStringCodec.Write(buffer, 2, 10, "ABC", model);
    Equal((byte)0xCC, buffer[1], "Prefix guard");
    Equal((byte)0xCC, buffer[2 + header + 10], "Suffix guard");
    Equal((byte)3, buffer[2 + header - 1], "Current length byte");
    Equal((byte)65, buffer[2 + header], "First character byte");
    if (header == 2)
    {
        Equal((byte)10, buffer[2], "Maximum length byte");
        Equal("ABC", S7.GetStringAt(buffer, 2), "Snap7 read compatibility");
        var snap7 = new byte[16];
        S7.SetStringAt(snap7, 2, 10, "XYZ");
        Equal("XYZ", PlcStringCodec.Read(snap7, 2, model), "Snap7 write compatibility");
    }
    PlcStringCodec.Write(buffer, 2, 10, "X", model);
    Equal("X", PlcStringCodec.Read(buffer, 2, model), "Shorter overwrite ignores old tail");
    PlcStringCodec.Write(buffer, 2, 10, "", model);
    Equal("", PlcStringCodec.Read(buffer, 2, model), "Empty overwrite");
    var maximum = new string('Z', 254);
    var full = new byte[254 + header];
    PlcStringCodec.Write(full, 0, 254, maximum, model);
    Equal(maximum, PlcStringCodec.Read(full, 0, model), "Maximum length at buffer boundary");
    PlcStringCodec.Write(new byte[header], 0, 0, "", model);
    Throws<ArgumentOutOfRangeException>(() => PlcStringCodec.Write(buffer, 0, 255, "", model));
    Throws<ArgumentOutOfRangeException>(() => PlcStringCodec.Write(buffer, 0, -1, "", model));
    Throws<ArgumentOutOfRangeException>(() => PlcStringCodec.Read(buffer, -1, model));
    Throws<ArgumentOutOfRangeException>(() => PlcStringCodec.Read(buffer, int.MaxValue, model));
    Throws<ArgumentOutOfRangeException>(() => PlcStringCodec.Read(new byte[header - 1], 0, model));
    var untouched = (byte[])buffer.Clone();
    Throws<ArgumentException>(() => PlcStringCodec.Write(buffer, 2, 1, "AB", model));
    Equal(true, buffer.SequenceEqual(untouched), "Failed write leaves bytes untouched");
    Throws<ArgumentOutOfRangeException>(() => PlcStringCodec.Write(buffer, 15, 10, "A", model));
}
Throws<ArgumentOutOfRangeException>(() => PlcStringCodec.Read(new byte[] { 3, 65 }, 0, PlcModel.S7200Smart));
Throws<ArgumentException>(() => PlcStringCodec.Read(new byte[] { 255 }, 0, PlcModel.S7200Smart));
Throws<ArgumentException>(() => PlcStringCodec.Read(new byte[] { 1, 2, 65, 66 }, 0, PlcModel.S71200));

// Legacy projects retain their original format; every model survives XML persistence.
var serializer = new XmlSerializer(typeof(ProjectFile));
var legacy = (ProjectFile)serializer.Deserialize(new StringReader("<Project IpAddress=\"127.0.0.1\" />"));
Equal(PlcModel.S71200, legacy.PlcModel, "Legacy project default");
foreach (var model in Enum.GetValues<PlcModel>())
{
    using var xml = new StringWriter();
    serializer.Serialize(xml, new ProjectFile { PlcModel = model });
    var loaded = (ProjectFile)serializer.Deserialize(new StringReader(xml.ToString()));
    Equal(model, loaded.PlcModel, "Model persistence");
}

var running = new RunningSnap7ServerVM();
var notifier = (ISaveNotifier)Activator.CreateInstance(typeof(ISaveNotifier).Assembly.GetType("S7SvrSim.Services.SaveNotifier"));
var config = new ConfigSnap7ServerVM(notifier);
Equal(2, Enum.GetValues<PlcModel>().Length, "Only two PLC models exist");
Equal(2, config.PlcModels.Count, "Only two PLC models are offered");
Locator.CurrentMutable.RegisterConstant(running);
Locator.CurrentMutable.RegisterConstant(config);
Locator.CurrentMutable.RegisterConstant(new MsgLoggerVM());
typeof(ISaveNotifier).GetMethod("NotifyNeedSave", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
    .Invoke(notifier, new object[] { false });
var formatChanged = false;
config.PropertyChanged += (_, e) => formatChanged |= e.PropertyName == nameof(config.StringFormatDescription);
config.PlcModel = PlcModel.S7200Smart;
Equal(true, notifier.NeedSave, "Model changes mark project dirty");
Equal(true, formatChanged, "Format hint updates");

using var settings = new TestAddressSettings();
var calc = new StringCalc(settings);
var signal = new StringSignal { Length = 9 };
Equal(10, calc.CalcAddressUsed(signal).IndexSize, "SMART address size");
settings.Write(new UpdateAddressOptions(false, false, false, false, true));
Equal(10, calc.CalcAddressUsed(signal).IndexSize, "SMART ten-byte ceiling boundary");
config.PlcModel = PlcModel.S71200;
Equal(20, calc.CalcAddressUsed(signal).IndexSize, "1200 ten-byte ceiling boundary");
settings.Write(new UpdateAddressOptions(false, false, false, false, false));
Equal(11, calc.CalcAddressUsed(signal).IndexSize, "1200 address size after model switch");

// Load actual .s7proj files through SoftwareProject, then save from the application configuration.
var env = new EnvProvider();
var python = new PyScriptRunner(null, null, null, null, null, NullLogger<PyScriptRunner>.Instance);
var pyConfig = new ConfigPyEngineVM(python, new PyPathService(env), notifier);
var watchState = new WatchStateCache();
var signals = new SignalsCollection(watchState, settings, null, null, notifier);
Locator.CurrentMutable.RegisterConstant(pyConfig);
Locator.CurrentMutable.RegisterConstant(signals);
Locator.CurrentMutable.RegisterConstant(new SignalWatchVM(null, watchState, notifier, null));
var projectDirectory = Path.Combine(Path.GetTempPath(), $"S7SvrSim-regression-{Guid.NewGuid():N}");
Directory.CreateDirectory(projectDirectory);
var smartPath = Path.Combine(projectDirectory, "smart.s7proj");
var s71200Path = Path.Combine(projectDirectory, "s71200.s7proj");
var legacyPath = Path.Combine(projectDirectory, "legacy.s7proj");
try
{
    new ProjectFile { PlcModel = PlcModel.S7200Smart }.Save(smartPath);
    new ProjectFile { PlcModel = PlcModel.S71200 }.Save(s71200Path);
    File.WriteAllText(legacyPath, "<Project IpAddress=\"127.0.0.1\" />");
    foreach (var (path, expected) in new[]
    {
        (smartPath, PlcModel.S7200Smart),
        (s71200Path, PlcModel.S71200),
        (smartPath, PlcModel.S7200Smart),
        (legacyPath, PlcModel.S71200),
    })
    {
        var project = new SoftwareProject(path, null, null, env, notifier);
        project.Load();
        Equal(expected, config.PlcModel, "Loaded project replaces previous model");
        Equal(false, notifier.NeedSave, "Loaded model does not leave project dirty");
        Equal(expected == PlcModel.S7200Smart ? 10 : 11,
            calc.CalcAddressUsed(signal).IndexSize, "Project model drives address allocation");
    }
    var savedProject = new SoftwareProject(smartPath, null, null, env, notifier);
    savedProject.Load();
    config.PlcModel = PlcModel.S71200;
    savedProject.Save();
    Equal(PlcModel.S71200, ProjectFile.Load(smartPath).PlcModel, "Saving application configuration persists model");
    config.PlcModel = PlcModel.S7200Smart;
    savedProject.Load();
    Equal(PlcModel.S71200, config.PlcModel, "Reload restores saved model");
}
finally
{
    foreach (var path in new[] { smartPath, s71200Path, legacyPath }) File.Delete(path);
    Directory.Delete(projectDirectory);
}

// Exercise the same services used by monitoring, manual operations and scripts in all areas.
var db = new S7DataBlockService(null, NullLogger<IS7DataBlockService>.Instance);
var assembly = typeof(S7DataBlockService).Assembly;
foreach (var model in Enum.GetValues<PlcModel>())
{
    running.PlcModel = model;
    config.PlcModel = model;
    running.Clear();
    foreach (var area in Enum.GetValues<AreaKind>())
    {
        var bytes = new byte[32];
        running.Add(new RunningServerItem { AreaKind = area, BlockNumber = 1, BlockSize = bytes.Length, Bytes = bytes });
        var className = area switch
        {
            AreaKind.DB => "S7DBlock",
            AreaKind.MB => "S7MBlock",
            AreaKind.IB => "S7IBlock",
            AreaKind.QB => "S7QBlock",
            _ => throw new Exception(),
        };
        var constructorArgs = area == AreaKind.DB
            ? new object[] { db, 1 }
            : new object[] { null, NullLogger<S7DataBlockService>.Instance };
        var block = (IS7Block)Activator.CreateInstance(assembly.GetType($"S7SvrSim.Services.S7Blocks.{className}"), constructorArgs);
        var monitored = new StringSignal { Address = new SignalAddress { Index = 2 }, Length = 10 };
        monitored.SetValue(block, "ABC");
        Equal((byte)3, bytes[2 + PlcStringCodec.HeaderSize(model) - 1], $"{area} write header");
        var raw = model == PlcModel.S7200Smart ? new byte[] { 3, 88, 89, 90 } : new byte[] { 10, 3, 88, 89, 90 };
        raw.CopyTo(bytes, 2);
        monitored.Refresh(block);
        Equal("XYZ", (string)monitored.Value, $"{area} monitor external bytes");
        Equal("XYZ", block.ReadString(2), $"{area} script/manual read");
        config.PlcModel = model == PlcModel.S7200Smart ? PlcModel.S71200 : PlcModel.S7200Smart;
        Equal("XYZ", block.ReadString(2), $"{area} running model remains until restart");
    }
}
Console.WriteLine($"PASS: {checks} regression checks.");

sealed class TestAddressSettings : ISetting<UpdateAddressOptions>, IDisposable
{
    private readonly BehaviorSubject<UpdateAddressOptions> subject = new(new(false, false, false, false, false));
    public IObservable<UpdateAddressOptions> Value => subject;
    public void Write(UpdateAddressOptions value) => subject.OnNext(value);
    public void Dispose() => subject.Dispose();
}
