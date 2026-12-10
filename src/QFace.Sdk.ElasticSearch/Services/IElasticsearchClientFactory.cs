namespace QFace.Sdk.Elasticsearch.Services;

public interface IElasticsearchClientFactory
{
    IOpenSearchClient GetClient();
}
