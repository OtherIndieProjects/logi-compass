using AAALogistics.Domain.Chat;
using Microsoft.EntityFrameworkCore;

namespace AAALogistics.Infrastructure.Persistence;

public sealed partial class ApplicationDbContext
{
    public DbSet<ChatChannel> ChatChannels => Set<ChatChannel>();

    public DbSet<ChatChannelMember> ChatChannelMembers => Set<ChatChannelMember>();

    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    public DbSet<ChatChannelReadState> ChatChannelReadStates => Set<ChatChannelReadState>();

    private void ConfigureChat(ModelBuilder builder)
    {
        builder.Entity<ChatChannel>(channel =>
        {
            channel.ToTable("chat_channels");
            channel.HasKey(value => value.Id);
            channel.Property(value => value.Kind).HasConversion<string>().HasMaxLength(20);
            channel.Property(value => value.Code).HasMaxLength(80);
            channel.Property(value => value.Title).HasMaxLength(120);
            channel.HasIndex(value => value.Code).IsUnique();
        });

        builder.Entity<ChatChannelMember>(member =>
        {
            member.ToTable("chat_channel_members");
            member.HasKey(value => value.Id);
            member.HasIndex(value => new { value.ChannelId, value.UserId }).IsUnique();
            member.HasOne<ChatChannel>()
                .WithMany()
                .HasForeignKey(value => value.ChannelId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ChatMessage>(message =>
        {
            message.ToTable("chat_messages");
            message.HasKey(value => value.Id);
            message.Property(value => value.AuthorUserName).HasMaxLength(100);
            message.Property(value => value.Body).HasMaxLength(ChatMessage.MaxBodyLength);
            message.Property(value => value.ClientApp).HasMaxLength(40);
            message.HasIndex(value => new { value.ChannelId, value.CreatedUtc });
            message.HasOne<ChatChannel>()
                .WithMany()
                .HasForeignKey(value => value.ChannelId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ChatChannelReadState>(read =>
        {
            read.ToTable("chat_channel_read_states");
            read.HasKey(value => value.Id);
            read.HasIndex(value => new { value.ChannelId, value.UserId }).IsUnique();
            read.HasOne<ChatChannel>()
                .WithMany()
                .HasForeignKey(value => value.ChannelId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
