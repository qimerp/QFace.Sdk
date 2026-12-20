namespace QimErp.Shared.Common;

public static class AppConstant
{
    public const string DefaultTenantId = "default";
    public const string DevTenantId = "hubtel";

    public static class BlobStorage
    {
        public static class Folders
        {
            public const string Employees = "employees";
            public const string Vendors = "vendors";
            public const string Customers = "customers";
            public const string Products = "products";
            public const string Invoices = "invoices";
            public const string Payments = "payments";
            public const string Reports = "reports";
            public const string Templates = "templates";
        }

        public static class EmployeeDocuments
        {
            public static string GetEmployeeDocumentsFolder(Guid employeeId, string? documentType = null)
            {
                var basePath = $"qimerp/{Folders.Employees}/{employeeId}";
                return documentType != null ? $"{basePath}/{documentType}" : basePath;
            }

            public static string GetEmployeeDocumentsFolderWithTenant(Guid employeeId, string? documentType = null,
                string? tenantId = null)
            {
                var tenant = tenantId ?? DefaultTenantId;
                var basePath = $"{tenant}/{Folders.Employees}/{employeeId}";
                return documentType != null ? $"{basePath}/{documentType}" : basePath;
            }
        }
    }
}
