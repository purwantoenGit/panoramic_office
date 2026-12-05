namespace PanoramicAdmin.Models;

/// <summary>Tautan dashboard milik satu produk. Nanti dapat diisi dari tabel yang dikelola admin.</summary>
public sealed record ProductLink(string Title, string Description, string Url);
