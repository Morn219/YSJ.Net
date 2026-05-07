using FTFWinForm.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Configuration;
using System.Security.Cryptography;
using YSJ.Net;

namespace FTFWinForm
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {

            bool createdNew;
            using Mutex mutex = new(true, "ysjaljgybz219_FTF", out createdNew);
            if (createdNew)
            {
                // To customize application configuration such as set high DPI settings or default font,
                // see https://aka.ms/applicationconfiguration.
                ApplicationConfiguration.Initialize();
                var context = new FTFDbContext();
                if (!context.Contacts.Any())
                {
                    var form = new SetSelfInfoForm();
                    form.VisibleChanged += async (_, _) =>
                    {
                        if (form.Visible || !form.IsConfirm) return;
                        var contact = new YSJ.Chat.Contact() { PublicKey = ECDsa.Create(GlobalExtension.s_curve).ExportECPrivateKeyPem() };
                        form.SetValueToContact(contact);
                        context.Contacts.Add(contact);
                        context.SaveChanges();
                        context.Dispose();
                        bool isClose = true;
                        var mainForm = new MainForm(form);
                        WaitMomentForm wmf = new(async (x) =>
                        {
                            MainForm.s_GlobalForm = mainForm;
                            await mainForm.InitAsync();
                            isClose = false;
                            x.Close();
                        });

                        wmf.FormClosed += (_, _) =>
                        {
                            if (isClose)
                            {
                                form.Close();
                                return;
                            }
                            else
                            {
                                mainForm.FormClosed += (_, _) => form.Close();
                                mainForm.Show();
                            }
                        };
                        wmf.Show();

                    };
                    Application.Run(form);
                }
                else
                {
                    context.Dispose();

                    WaitMomentForm wmf = new(async x =>
                    {
                        var mainForm = new MainForm(x);
                        MainForm.s_GlobalForm = mainForm;
                        await mainForm.InitAsync();
                        x.Visible = false;
                        mainForm.FormClosed += (_, _) => x.Close();
                        mainForm.Show();
                    });
                    Application.Run(wmf);
                }
            }
            else
            {
                return;
            }


        }
    }
}