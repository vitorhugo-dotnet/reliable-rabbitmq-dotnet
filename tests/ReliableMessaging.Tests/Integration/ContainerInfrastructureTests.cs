using Npgsql;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

namespace ReliableMessaging.Tests.Integration;

public sealed class ContainerInfrastructureTests
{
    [Fact]
    [Trait("Category", "Integration")]
    public async Task RabbitMq_and_PostgreSql_containers_accept_connections()
    {
        await using var rabbitMq = new RabbitMqBuilder("rabbitmq:4-management").Build();
        await using var postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
        await Task.WhenAll(rabbitMq.StartAsync(), postgres.StartAsync());

        var rabbitFactory = new ConnectionFactory { Uri = new Uri(rabbitMq.GetConnectionString()) };
        await using var rabbitConnection = await rabbitFactory.CreateConnectionAsync();
        await using var postgresConnection = new NpgsqlConnection(postgres.GetConnectionString());
        await postgresConnection.OpenAsync();

        Assert.True(rabbitConnection.IsOpen);
        Assert.Equal(System.Data.ConnectionState.Open, postgresConnection.State);
    }
}
