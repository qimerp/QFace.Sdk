# QFace.Sdk.RabbitMq

RabbitMQ integration for .NET applications using actor-based consumers and publishers.

## Consumer recovery in 1.1.5

With RabbitMq.AutomaticRecoveryEnabled enabled, consumer subscriptions retry startup failures, channel shutdown and broker cancellations with exponential backoff up to 60 seconds. Consumers share a connection and use separate channels. Each delivery is copied before leaving the RabbitMQ callback and acknowledged on its original channel after the handler completes.

Delivery remains at least once. Use idempotent handlers, return a faulted task when processing fails, and track queue depth, subscriber counts and downstream outcomes separately. Publisher retry settings do not limit automatic consumer recovery.
