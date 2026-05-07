using System.Security.Cryptography;

while (true)
{
    Console.Write("请输入密钥文件名称（包含路径）:");
    string? path = Console.ReadLine();
    if (string.IsNullOrEmpty(path))
    {
        Console.WriteLine("路径有误，请重试");
        continue;
    }
    try
    {
 
        using var rsa = RSA.Create(2048);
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
        File.WriteAllText(path, rsa.ExportEncryptedPkcs8PrivateKeyPem(password, new PbeParameters( PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 10000)));
        Console.Write("密钥文件已生成，是否继续（y/n）：");
        if (Console.ReadKey().KeyChar == 'y') continue;
        else return;
    }
    catch (Exception e)
    {
        Console.WriteLine($"出现异常，详情:{e.Message}，\n是否重新开始？y/n，");
        if (Console.ReadKey().KeyChar == 'y')
        {
            Console.Write("\n");
            continue;
        }
        else return;
    }

}