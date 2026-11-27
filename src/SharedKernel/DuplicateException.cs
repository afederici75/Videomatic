namespace Videomatic.SharedKernel;

/// <summary>Something that may be saved only once has been saved already.</summary>
public sealed class DuplicateException(Exception inner) : Exception("Already saved.", inner);
