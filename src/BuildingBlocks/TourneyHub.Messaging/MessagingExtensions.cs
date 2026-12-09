using MassTransit;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TourneyHub.Messaging;

public static class MessagingExtensions
{
    /// <summary>
    /// MassTransit + RabbitMQ + Transactional Outbox на БД сервиса.
    /// Publish внутри HTTP-запроса пишет сообщение в таблицу OutboxMessage той же транзакцией, что и данные,
    /// фоновая служба доставляет его в брокер. На стороне получателя Inbox отсекает дубликаты.
    /// Health check шины (тег "ready") MassTransit регистрирует сам.
    /// </summary>
    public static WebApplicationBuilder AddMessaging<TDbContext>(
        this WebApplicationBuilder builder,
        Action<IBusRegistrationConfigurator>? configureConsumers = null)
        where TDbContext : DbContext
    {
        var rabbit = builder.Configuration.GetSection(RabbitMqOptions.SectionName).Get<RabbitMqOptions>()
            ?? new RabbitMqOptions();

        builder.Services.AddMassTransit(bus =>
        {
            bus.SetKebabCaseEndpointNameFormatter();

            bus.AddEntityFrameworkOutbox<TDbContext>(outbox =>
            {
                outbox.UsePostgres();
                outbox.UseBusOutbox();
                outbox.QueryDelay = TimeSpan.FromSeconds(1);
            });

            bus.AddConfigureEndpointsCallback((context, _, endpoint) =>
            {
                // Повтор всей обработки при временных ошибках и конфликтах версий
                endpoint.UseMessageRetry(retry => retry.Intervals(100, 500, 1000, 2000, 5000));
                // Inbox (дедупликация) + Outbox для сообщений, опубликованных из обработчика
                endpoint.UseEntityFrameworkOutbox<TDbContext>(context);
            });

            configureConsumers?.Invoke(bus);

            bus.UsingRabbitMq((context, cfg) =>
            {
                cfg.Host(rabbit.Host, rabbit.VirtualHost, host =>
                {
                    host.Username(rabbit.Username);
                    host.Password(rabbit.Password);
                });

                cfg.ConfigureEndpoints(context);
            });
        });

        return builder;
    }

    /// <summary>Таблицы Inbox/Outbox MassTransit в модели EF Core сервиса.</summary>
    public static void AddMessagingEntities(this ModelBuilder modelBuilder)
    {
        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();
    }
}