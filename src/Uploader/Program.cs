using System.Net.Sockets;
using System.Text;
using Uploader;
using UploaderCore;

Http.UserAgent = "CommonsDiversifiedUploader/0.2 (Linux; native app)";
if (Environment.GetEnvironmentVariable("CDU_LANG") is { Length: > 0 } language) L.Language = language;
Strings.Register();

// Tek örnek: ikinci başlatma (tarayıcının oturum onayından sonra özel şemalı adresle yaptığı da) iletisini
// kullanıcıya özel bir yuvadan çalışan pencereye bırakıp çıkar. Oturum veri yolunda ad sahiplenilmez;
// kısıtlı paketlerde (snap) bu ayrıca izin gerektirir.
var runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } dir ? dir : Path.GetTempPath();
var endpoint = new UnixDomainSocketEndPoint(Path.Combine(runtime, "tr.tall.CommonsDiversifiedUploader.sock"));
var message = args.FirstOrDefault(a => a.StartsWith(OAuth.CallbackScheme + ":", StringComparison.Ordinal)) ?? "";
try
{
    using var client = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    client.Connect(endpoint);
    client.Send(Encoding.UTF8.GetBytes(message));
    return 0;
}
catch (SocketException) { /* Çalışan örnek yok; bu örnek pencereyi açar. */ }

var app = Adw.Application.New("tr.tall.CommonsDiversifiedUploader", Gio.ApplicationFlags.NonUnique | Gio.ApplicationFlags.HandlesOpen);
MainWindow? window = null;
SynchronizationContext? ui = null;

MainWindow Show()
{
    ui ??= SynchronizationContext.Current;
    window ??= new MainWindow(app);
    window.Present();
    return window;
}

void Receive(string address)
{
    Console.Error.WriteLine(address.Length > 0 ? "Sign-in address received" : "Activated by another launch");
    var target = Show();
    if (address.Length > 0) target.CompleteLogin(address);
}

Socket? listener = null;
try
{
    Directory.CreateDirectory(runtime);
    File.Delete(endpoint.ToString());
    listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
    listener.Bind(endpoint);
    listener.Listen(4);
    _ = Task.Run(async () =>
    {
        var buffer = new byte[8192];
        while (true)
        {
            using var peer = await listener.AcceptAsync();
            var text = new StringBuilder();
            int read;
            while (text.Length < buffer.Length && (read = await peer.ReceiveAsync(buffer)) > 0) text.Append(Encoding.UTF8.GetString(buffer, 0, read));
            var address = text.ToString();
            ui?.Post(_ => Receive(address), null);
        }
    });
}
catch (Exception e) when (e is SocketException or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Single-instance socket unavailable: {e.Message}");
}

app.OnActivate += (_, _) => Show();
app.OnOpen += (_, e) =>
{
    var target = Show();
    foreach (var file in e.Files)
        if (file.GetUri() is { } uri && uri.StartsWith(OAuth.CallbackScheme + ":", StringComparison.Ordinal)) target.CompleteLogin(uri);
};
// GApplication, C'deki argv gibi ilk öğeyi program adı sayar; onsuz ilk bağımsız değişken yutulur.
var code = app.RunWithSynchronizationContext(["commons-diversified-uploader", .. args]);
listener?.Dispose();
try { File.Delete(endpoint.ToString()); } catch (IOException) { }
return code;
