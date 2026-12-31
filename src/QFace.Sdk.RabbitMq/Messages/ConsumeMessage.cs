namespace QFace.Sdk.RabbitMq.Messages;

internal sealed record ConsumeMessage(IModel Channel, ulong DeliveryTag, byte[] Body);
