namespace ComfyUI.Scribe.Server
{
    /// <summary>
    /// Shared multipart → byte[] read used by preview publish/workflow and similar paths.
    /// </summary>
    public static class FormFileBytes
    {
        public static async Task<byte[]> ReadAllAsync(IFormFile file, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(file);

            if (file.Length <= 0)
            {
                return [];
            }

            // Prefer the known length to avoid MemoryStream growth copies.
            var length = file.Length;
            if (length <= int.MaxValue)
            {
                var buffer = new byte[(int)length];
                await using var stream = file.OpenReadStream();
                var offset = 0;
                while (offset < buffer.Length)
                {
                    var read = await stream.ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), cancellationToken);
                    if (read == 0)
                    {
                        break;
                    }

                    offset += read;
                }

                if (offset == buffer.Length)
                {
                    return buffer;
                }

                return buffer.AsSpan(0, offset).ToArray();
            }

            await using (var stream = file.OpenReadStream())
            {
                using var memory = new MemoryStream();
                await stream.CopyToAsync(memory, cancellationToken);
                return memory.ToArray();
            }
        }
    }
}
