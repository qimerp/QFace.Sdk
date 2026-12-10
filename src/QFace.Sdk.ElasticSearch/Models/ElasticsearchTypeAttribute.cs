namespace QFace.Sdk.Elasticsearch.Models;

[AttributeUsage(AttributeTargets.Class)]
public class ElasticsearchTypeAttribute : Attribute
{
    public string Name { get; set; }

    public ElasticsearchTypeAttribute(string name)
    {
        Name = name;
    }
}
