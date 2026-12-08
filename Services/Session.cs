using Tellus.Desktop.Models;

namespace Tellus.Desktop.Services;

public static class Session
{
    public static Usuario? UsuarioAtual { get; private set; }

    /// <summary>
    /// Chave AES-256 (base64) do log do usuário logado. Null se não configurado.
    /// Vive só em memória — não é persistida.
    /// </summary>
    public static string? LogKey { get; private set; }

    public static bool Autenticado => UsuarioAtual != null;

    public static void Iniciar(Usuario usuario, string? logKey = null)
    {
        UsuarioAtual = usuario;
        LogKey = logKey;
    }

    public static void Encerrar()
    {
        UsuarioAtual = null;
        LogKey = null;
    }
}