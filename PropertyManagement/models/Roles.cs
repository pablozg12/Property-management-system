namespace PropertyManagement.Models;

public static class Roles
{
    // Un superadmin tiene también el rol Admin: puede hacer todo lo que hace un administrador
    public const string SuperAdmin = "SuperAdmin";
    public const string Admin = "Admin";
    public const string Client = "Client";
}
