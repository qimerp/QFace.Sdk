namespace QFace.Sdk.AI.Models;

public class EmbeddingRequest
{
    public string Text { get; set; } = string.Empty;

    public string? Provider { get; set; }

    public string? Model { get; set; }
}

public class EmbeddingResponse
{
    public float[] Embedding { get; set; } = [];

    public string Provider { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public int Dimensions => Embedding.Length;
}
