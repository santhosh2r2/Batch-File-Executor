namespace Batch.File.Executor.Service;

public sealed record ValidationResult(bool IsValid, string Message)
{
    public static readonly ValidationResult Valid = new(true, "File is valid");
    public static ValidationResult Invalid(string message) => new(false, message);
}

/// <summary>Checks used by the New file and Upload dialogs before a file is saved.</summary>
public static class BatchFileValidator
{
    public const int MaxNameLength = 100;

    public const string PauseMessage =
        "File is not valid. Remove the \"pause\" command (use \"Add pause at the end of file\" in the file settings instead).";

    /// <param name="existingNames">Names already in use; compared case-insensitively.</param>
    /// <param name="currentName">When renaming, the file's own current name, which is allowed.</param>
    public static ValidationResult Validate(string? name, string? content, IEnumerable<string> existingNames, string? currentName = null)
    {
        var nameResult = ValidateName(name, existingNames, currentName);
        return nameResult.IsValid ? ValidateContent(content) : nameResult;
    }

    public static ValidationResult ValidateName(string? name, IEnumerable<string> existingNames, string? currentName = null)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
            return ValidationResult.Invalid("Enter a filename.");
        if (trimmed.Length > MaxNameLength)
            return ValidationResult.Invalid($"The filename can have at most {MaxNameLength} characters.");

        var isOwnName = currentName != null && string.Equals(trimmed, currentName.Trim(), StringComparison.OrdinalIgnoreCase);
        if (!isOwnName && existingNames.Any(n => string.Equals(n.Trim(), trimmed, StringComparison.OrdinalIgnoreCase)))
            return ValidationResult.Invalid($"A file named \"{trimmed}\" already exists.");

        return ValidationResult.Valid;
    }

    public static ValidationResult ValidateContent(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return ValidationResult.Invalid("The file has no content.");
        if (BatchScript.ContainsPause(content))
            return ValidationResult.Invalid(PauseMessage);
        return ValidationResult.Valid;
    }
}
