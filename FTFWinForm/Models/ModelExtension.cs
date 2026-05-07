using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml.Linq;
using YSJ.Chat;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;
using static YSJ.Chat.ChatClient;

namespace FTFWinForm.Models
{



    // 消息实体
    public static class ModelExtension
    {
        private static readonly ConditionalWeakTable<Contact, Image> _imageCache = [];
        public static int SelfId { get; set; } = -1;

        extension(ChatMessage message)
        {

            public string? GetFullPathIfFile()
            {
                if (message.Type != MessageType.File || string.IsNullOrEmpty(message.Content)) return null;
                string? path = null;
                try
                {
                    path = Path.Combine(Properties.Settings1.Default.FilePath, Path.GetFileName(ChatFile.FromString(message.Content).FullName));
                }
                catch (Exception) { }
                return path;
            }
            public static string? GetLocalFilePath(ChatFile file)
            {

                string? path = null;
                try
                {
                    var temstring = Path.GetFileName(file.FullName);
                    path = Path.Combine(Properties.Settings1.Default.FilePath, temstring);

                }
                catch (Exception) { }
                return path;
            }
            public static string? GetLocalFilePath(string fileName)
            {

                string? path = null;
                try
                {
                    var temstring = Path.GetFileName(fileName);
                    path = Path.Combine(Properties.Settings1.Default.FilePath, temstring);

                }
                catch (Exception) { }
                return path;
            }
        }

        extension(Contact contact)
        {



            public Image? AvatarImage
            {
                get
                {
                    var Avatar = contact.Avatar;
                    if (Avatar is null)
                    {
                        return null;
                    }
                    if (_imageCache.TryGetValue(contact, out var value))
                    {
                        if(value is not null)return (Image)(value.Clone());
                    }
                    Image? image = null;
                    try
                    {
                        image = Image.FromStream(new MemoryStream(Convert.FromBase64String(Avatar)));
                    }
                    catch (Exception) { return null; }
                    _imageCache.AddOrUpdate(contact, image);
                    return (Image)(image.Clone());
                }
            }

       

            public bool IsSelf => SelfId ==contact. Id;

            public byte[] ToBytes()
            {
                byte[]? bytes_name;
                if (contact.Name is null) bytes_name = null;
                else bytes_name = UTF8Encoding.UTF8.GetBytes(contact.Name);
                byte[]? bytes_status;
                if (contact.Status is null) bytes_status = null;
                else bytes_status = UTF8Encoding.UTF8.GetBytes(contact.Status);
                byte[]? bytes_avatar;
                if (contact.Avatar is null) bytes_avatar = null;
                else bytes_avatar = UTF8Encoding.UTF8.GetBytes(contact.Avatar);

                int length = (bytes_name is null ? 2 : 2 + bytes_name.Length) + (bytes_status is null ? 2 : 2 + bytes_status.Length) + (bytes_avatar is null ? 2 : 2 + bytes_avatar.Length);

                byte[] buffer = new byte[length];
                int index = 0;
                if (bytes_name is null)
                {

                    index += 2;
                }
                else
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(), (ushort)bytes_name.Length);
                    bytes_name.CopyTo(buffer.AsSpan(2..));
                    index += (2 + (ushort)bytes_name.Length);

                }
                if (bytes_status is null)
                {

                    index += 2;
                }
                else
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(index..), (ushort)bytes_status.Length);
                    index += 2;
                    bytes_status.CopyTo(buffer.AsSpan(index..));
                    index += (ushort)bytes_status.Length;

                }
                if (bytes_avatar is not null)
                {
                    BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(index..), (ushort)bytes_avatar.Length);
                    index += 2;
                    bytes_avatar.CopyTo(buffer.AsSpan(index..));


                }
                return buffer;
            }

            public void FromBytes(ReadOnlyMemory<byte> buffer)
            {
                string? name, status, avatar;
                try
                {
                    int index = 0;

                    int name_length = BinaryPrimitives.ReadUInt16LittleEndian(buffer.Span);
                    if (name_length == 0) name = null;
                    else
                    {
                        name = UTF8Encoding.UTF8.GetString(buffer.Span.Slice(2, name_length));
                    }
                    index += (2 + name_length);
                    int status_length = BinaryPrimitives.ReadUInt16LittleEndian(buffer.Span[index..]);
                    if (status_length == 0) status = null;
                    else
                    {
                        status = UTF8Encoding.UTF8.GetString(buffer.Span.Slice(index+2, status_length));
                    }
                    index += (2 + status_length);
                    int avatar_length = BinaryPrimitives.ReadUInt16LittleEndian(buffer.Span[index..]);
                    if (avatar_length == 0) avatar = null;
                    else
                    {
                        avatar = UTF8Encoding.UTF8.GetString(buffer.Span.Slice(2+ index, avatar_length));
                    }
                }
                catch (Exception)
                {
                    return;
                }
                contact.Name = name;
                contact.Status = status;
                contact.Avatar= avatar;
            }

        }
    }
}
