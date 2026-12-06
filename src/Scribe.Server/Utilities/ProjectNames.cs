namespace Scribe.Server
{
    public static class ProjectNames
    {
        public static string Validate(string? name)
        {
            var trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length is < 5 or > 50)
            {
                throw new ServerException(
                    ErrorCode.ProjectNameInvalid,
                    "Project name must be 5–50 characters.",
                    StatusCodes.Status400BadRequest);
            }

            return trimmed;
        }

        public static string NormalizeRole(string? role)
        {
            var trimmed = (role ?? string.Empty).Trim();
            if (string.Equals(trimmed, DataConstants.ProjectAssetRole_Source, StringComparison.OrdinalIgnoreCase))
            {
                return DataConstants.ProjectAssetRole_Source;
            }

            if (string.Equals(trimmed, DataConstants.ProjectAssetRole_Output, StringComparison.OrdinalIgnoreCase))
            {
                return DataConstants.ProjectAssetRole_Output;
            }

            throw new ServerException(
                ErrorCode.ProjectAssetRoleInvalid,
                "Asset role must be Source or Output.",
                StatusCodes.Status400BadRequest);
        }
    }
}
