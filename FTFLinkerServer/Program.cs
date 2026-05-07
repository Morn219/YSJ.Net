using System.Net;
using System.Reflection.Metadata;
using System.Security.Cryptography;
using YSJ.Net;
using YSJ.Net.P2P;


var keyinfo=GetKeyInfo();
if (keyinfo is null) return;
Console.Write("请输入服务器最大链接量：");
int maxConn = int.Parse(Console.ReadLine()!);
P2PServer.Init(maxConn, keyinfo);
TCPListener<TURNServer>.Init(maxConn,1024*32);

Console.Write("请输入P2P服务端口号：");
int sPort = int.Parse(Console.ReadLine()!);
Console.Write("请输入P2P打洞端口号：");
int lPort = int.Parse(Console.ReadLine()!);
Console.Write("请输入中继服务端口号：");
int tPort = int.Parse(Console.ReadLine()!);
Console.Write("是否开启IPV6？y/n");
IPAddress address;

address = Console.ReadKey().KeyChar == 'y' ? IPAddress.IPv6Any : IPAddress.Any;
Console.Write("\n");
var listener = new TCPListener<TURNServer>(new IPEndPoint(address, tPort), Environment.ProcessorCount);

listener.Open(100);
P2PServer.Open(address,sPort,lPort);
Console.WriteLine("服务器已开启，可随时输入以下命令管理密钥");
const string KEY_LOOK = "查看当前公钥";
const string NEXTKEY_LOOK = "查看下一个公钥";
const string OLDKEY_LOOK = "查看旧密钥";
const string KEY_MAKEEXPIRE = "更换当前密钥";
const string KEY_SETNEXTKEY = "设置下一个密钥";
const string KEY_CLEAROLDKEY = "清除旧密钥";

Console.WriteLine($"①：\x1b[32m {KEY_LOOK} \x1b[0m");
Console.WriteLine($"②：\x1b[32m {NEXTKEY_LOOK} \x1b[0m");
Console.WriteLine($"③：\x1b[32m {OLDKEY_LOOK} \x1b[0m");
Console.WriteLine($"④：\x1b[32m {KEY_MAKEEXPIRE} \x1b[0m");
Console.WriteLine($"⑤：\x1b[32m {KEY_SETNEXTKEY} \x1b[0m");

Console.WriteLine($"⑦：\x1b[32m {KEY_CLEAROLDKEY} \x1b[0m");
while (true)
{
    string? text = Console.ReadLine();
    if (string.IsNullOrEmpty(text)) continue;
    switch (text)
    {
        case KEY_LOOK:
            {
                var key = P2PServer.GetCurrentPublicKey();
                if (key is null)
                {
                    Console.WriteLine("当前密钥为空");
                    break;
                }
                (string publicpem, DateTime time) = key.Value;
                Console.WriteLine($"{publicpem}\n过期时间：{time}");
                break;
            }
        case NEXTKEY_LOOK:
            {
                var key = P2PServer.GetNextPublicKey();
                if (key is null)
                {
                    Console.WriteLine("下一个密钥为空");
                    break;
                }
                (string publicpem, DateTime time) = key.Value;
                Console.WriteLine($"{publicpem}\n过期时间：{time}");
                break;
            }
        case OLDKEY_LOOK:
            {
                var key = P2PServer.GetOldPublicKey();
                if (key is null)
                {
                    Console.WriteLine("旧密钥为空");
                    break;
                }
             
                Console.WriteLine(key);
                break;
            }
        case KEY_MAKEEXPIRE:
            {
                var key= GetKeyInfo();
                if (key is null)
                {
                    break;
                }
                Console.Write("是否保留当前密钥作为旧密钥(y/n)：");
                try
                {
                    P2PServer.UpdateKey(key, Console.ReadKey().KeyChar == 'y');
                }
                catch (Exception e)
                {
                    Console.Write("\n");
                    Console.WriteLine($"密钥更新失败，详情：{e.Message}");
                    break;
                }
                Console.Write("\n");
                Console.WriteLine("密钥已更新");
                break;
            }
        case KEY_SETNEXTKEY:
            {
                var key = GetKeyInfo();
                if (key is null)
                {
                    break;
                }
                P2PServer.SetNextKey(key);
                Console.WriteLine("已设置下一个密钥");
                break;
            }
        case KEY_CLEAROLDKEY:
            {
                P2PServer.ClearOldKey();
                Console.WriteLine("旧密钥已清除");
                break;
            }
        default:
            {
                Console.WriteLine("无效命令");
                break;
            }
    }
}


static KeyInfo? GetKeyInfo()
{
    KeyInfo? keyInfo;
    while (true)
    {
        Console.Write("请输入密钥文件路径:");
        string? path = Console.ReadLine();
        if (string.IsNullOrEmpty(path))
        {
            Console.WriteLine("路径有误，请重试");
            continue;
        }
        try
        {
            string encryptedKey = File.ReadAllText(path);
            using var rsa = RSA.Create();
            Console.Write("请输入密钥文件密码：");
            string password = string.Empty;
            while (true)
            {
                var key = Console.ReadKey(true);
                if (key.Key == ConsoleKey.Enter)
                {
                    break;
                }
                password += key.KeyChar;
                Console.Write("*");
            }
            Console.Write("\n");

            rsa.ImportFromEncryptedPem(encryptedKey, password);
            Console.Write("请输入密钥有效天数(从今天开始计算)：");
            int numDay = int.Parse(Console.ReadLine()!);
            keyInfo = new KeyInfo(rsa.ExportRSAPrivateKey(), rsa.ExportRSAPublicKey(), DateTime.Today.AddDays(numDay));
            break;
        }
        catch (Exception e)
        {
            Console.WriteLine($"出现异常，详情:{e.Message}，\n是否重新开始？y/n，");
            if (Console.ReadKey().KeyChar == 'y')
            {
                Console.Write("\n");
                continue;
            }
            else return null;
        }
       
    }
    return keyInfo; 
}
