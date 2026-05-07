using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;
using YSJ.Chat;

namespace FTFWinForm.Models
{
    public class FTFDbContext : DbContext
    {
        public DbSet<Session> Sessions { get; set; }
        public DbSet<Contact> Contacts { get; set; }
        public DbSet<ChatMessage> Messages { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder options)
        {

   
            options.UseSqlite($"Data Source={Properties.Settings1.Default.DbPath}");


        }
    }
}
