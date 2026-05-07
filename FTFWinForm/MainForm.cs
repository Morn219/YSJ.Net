using FTFWinForm.Controller;
using FTFWinForm.Controls;

using FTFWinForm.Models;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using YSJ.Chat;
using static YSJ.Chat.ChatClient;
using System.ComponentModel;
using System.Configuration;
using Microsoft.EntityFrameworkCore.Query.Internal;
namespace FTFWinForm
{
    public partial class MainForm : Form
    {
        internal static IWin32Window? s_GlobalForm;
        readonly Control _first;
        LinkerController _linker;
        bool isClosed;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string MyPublic
        {
            get => richTextBox1.Text;
            set => richTextBox1.Text = value;
        }

        public MainForm(Control first)
        {
            _first = first;
            InitializeComponent();
            this.FormClosing += async (x, y) =>
            {
                if (isClosed) return;
                isClosed = true;
                this.Visible = false;
                y.Cancel = true;
                Properties.Settings1.Default.Save();
                foreach (TabPage i in tabControl2.TabPages)
                {
                    await ((SessionControl)i.Controls[0]).CloseAsync();
                }
                Close();
            };
            textBox_linkerAddress.Text = Properties.Settings1.Default.P2PServerHost;
            textBox_linkerPort.Text = Properties.Settings1.Default.P2PServerPort.ToString();
            textBox_linker_linkPort.Text = Properties.Settings1.Default.P2PLinkServerPort.ToString();
            richTextBox_linkerPublic.Text = Properties.Settings1.Default.P2PServerPublic;
            textBox_filePath.Text = Properties.Settings1.Default.FilePath;
            textBox_messagePath.Text = Properties.Settings1.Default.DbPath;
            textBox_TURNPort.Text = Properties.Settings1.Default.TURNPort.ToString();

        }
        public async Task InitAsync()
        {
            using var dbContext = new FTFDbContext();
            var self = dbContext.Contacts.First();
            ModelExtension.SelfId = self.Id;
            ECDsa ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(self.PublicKey);
            MyPublic = ecdsa.ExportSubjectPublicKeyInfoPem();
            _linker = new(ecdsa);
            _linker.LinkerPublicUpdated += x =>
            {
                this.Invoke(() => richTextBox_linkerPublic.Text = x);
            };
            _linker.OnClosed += (x) =>
            {

                if (x == LinkerController.LinkerType.Lan) checkBox_lanlinker.Checked = false;
                else if (x == LinkerController.LinkerType.Public) checkBox_linker.Checked = false;

            };
            foreach (var i in await dbContext.Contacts.AsNoTracking().ToListAsync())
            {
                _first.Invoke(() => AddContact(i));
            }
            foreach (var i in await dbContext.Sessions.AsNoTracking().ToListAsync())
            {
                _first.Invoke(() => AddSession(i));
            }

        }
        void AddContact(Contact contact)
        {
            if (contact.IsDeleted) return;
            var c = new ContactControl() { Contact = contact };
            c.DoubleClick += async (_, _) =>
            {
                if (c.Contact is null) return;

                if (!c.Contact.IsSelf)
                {
                    using var context = new FTFDbContext();
                    var tc = await context.Contacts.Where(c => c.Id == contact.Id).Include(c => c.Session).FirstOrDefaultAsync();
                    if (tc is null) return;

                    if (tc.Session is null)
                    {
                        tc.Session = new Session() { Name = tc.Name };
                        await context.SaveChangesAsync();
                        AddSession(tc.Session);
                    }
                    else
                    {
                        if (tc.Session.IsDeleted)
                        {
                            tc.Session.IsDeleted = false;
                            await context.SaveChangesAsync();
                            AddSession(tc.Session);
                        }



                    }
                }
                else
                {
                    if (SetSelfInfoForm.ShowShareDialog(c.Contact))
                    {
                        c.Contact = c.Contact;
                        using var context = new FTFDbContext();
                        context.Contacts.Update(contact);
                        await context.SaveChangesAsync();
                        foreach (TabPage i in tabControl2.TabPages)
                        {
                            if (i.Controls.Count == 0) continue;
                            ((SessionControl)i.Controls[0]).UpdateSelf(c.Contact);
                        }
                    }
                }
            };
            c.Deleted += () =>
            {
                try
                {
                    foreach (TabPage i in tabControl2.TabPages)
                    {
                        bool isBreak = false;
                        foreach (var ii in ((SessionControl)i.Controls[0]).Model.Contacts)
                        {
                            if (ii.Id == contact.Id)
                            {
                                ii.IsDeleted = true;
                                isBreak = true;
                                break;
                            }
                        }
                        if (isBreak) break;
                    }
                }
                catch (Exception) { }
            };
            flowLayoutPanel1.Controls.Add(c);
        }
        async void AddSession(Session session)
        {
            if (session.IsDeleted) return;
            var sc = new SessionControl(session.Id) { Linker = _linker };



            var page = new TabPage
            {
                Text = string.IsNullOrEmpty(session.Name) ? "未知" : session.Name
            };
            page.Controls.Add(sc);
            tabControl2.TabPages.Add(page);
            sc.ContactUpdated += (x) =>
            {

                _first.Invoke(() =>
                {
                    page.Text = x.Name;
                    foreach (ContactControl i in flowLayoutPanel1.Controls)
                    {
                        if (i.Contact?.Id == x.Id)
                        {
                            i.Contact = x;
                        }
                    }
                });

            };
            await sc.InitAsync();
        }
        private void Main_Load(object sender, EventArgs e)
        {

        }

        private async void button1_Click(object sender, EventArgs e)
        {
            string? publicKey = AddContactForm.ShowShareDialog();
            if (string.IsNullOrEmpty(publicKey)) return;
            button1.Enabled = false;
            try
            {
                using var context = new FTFDbContext();

                var contact = await context.Contacts.Where(x => x.PublicKey == publicKey).FirstOrDefaultAsync();
                if (contact is null)
                {
                    contact = new Contact() { PublicKey = publicKey };
                    await context.AddAsync(contact);
                    AddContact(contact);
                }
                else
                {
                    if (contact.IsDeleted)
                    {
                        AddContact(contact);
                        contact.IsDeleted = false;
                    }

                }
                await context.SaveChangesAsync();

            }
            finally
            {
                button1.Enabled = true;
            }
        }

        private void textBox_linkerAddress_TextChanged(object sender, EventArgs e)
        {
            Properties.Settings1.Default.P2PServerHost = textBox_linkerAddress.Text;

        }

        private void textBox_linkerPort_TextChanged(object sender, EventArgs e)
        {
            if (int.TryParse(textBox_linkerPort.Text, out int port))
            {
                Properties.Settings1.Default.P2PServerPort = port;
            }
        }

        private void textBox_linker_linkPort_TextChanged(object sender, EventArgs e)
        {

            if (int.TryParse(textBox_linker_linkPort.Text, out int port))
            {
                Properties.Settings1.Default.P2PLinkServerPort = port;
            }

        }

        private void richTextBox_linkerPublic_TextChanged(object sender, EventArgs e)
        {
            Properties.Settings1.Default.P2PServerPublic = richTextBox_linkerPublic.Text;

        }

        private void textBox_messagePath_TextChanged(object sender, EventArgs e)
        {

            Properties.Settings1.Default.DbPath = textBox_messagePath.Text;
        }

        private void textBox_filePath_TextChanged(object sender, EventArgs e)
        {
            Properties.Settings1.Default.FilePath = textBox_filePath.Text;
        }


        private async void checkBox_linker_CheckedChanged(object sender, EventArgs e)
        {
            if (checkBox_linker.Checked)
            {
                try
                {
                    checkBox_linker.Enabled = false;
                    await _linker.OpenAsync(LinkerController.LinkerType.Public);

                }
                catch (Exception ee)
                {
                    checkBox_linker.Checked = false;
                    MessageBox.Show($"公网连接器开启失败，详情：{ee.Message}");
                }
                finally
                {
                    checkBox_linker.Enabled = true;
                }
            }
            else _linker.Close(LinkerController.LinkerType.Public);
        }

        private async void checkBox_lanlinker_CheckedChanged(object sender, EventArgs e)
        {
            if (checkBox_lanlinker.Checked)
            {
                try
                {
                    checkBox_lanlinker.Enabled = false;
                    await _linker.OpenAsync(LinkerController.LinkerType.Lan);
                    checkBox_lanlinker.Enabled = true;
                }
                catch (Exception ee)
                {
                    checkBox_lanlinker.Checked = false;
                    MessageBox.Show($"局域网连接器开启失败，详情：{ee.Message}");
                }
                finally
                {
                    checkBox_lanlinker.Enabled = true;
                }
            }
            else _linker.Close(LinkerController.LinkerType.Lan);
        }

        private void textBox_TURNPort_TextChanged(object sender, EventArgs e)
        {
            if (int.TryParse(textBox_TURNPort.Text, out int port))
            {
                Properties.Settings1.Default.TURNPort = port;
            }
        }
    }
}
