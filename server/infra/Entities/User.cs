namespace infra.Entities;

using LinqToDB.Mapping;

[Table(Name = "users")]
public class User
{
    [PrimaryKey]
    [Column("id")]
    public Guid Id { get; set; }

    [Column(columnName: "first_name"), NotNull] 
    public string FirstName { get; set; } = string.Empty;
    
    [Column(columnName: "last_name"), NotNull] 
    public string LastName { get; set; } = string.Empty;

    [Column(columnName: "email"), NotNull] 
    public string Email { get; set; } = string.Empty;
    
    [Column(columnName: "password_hash"), NotNull]
    public string PasswordHash { get; set; } = string.Empty;
    
    
    [Column(columnName: "role"), NotNull] 
    public Role Role { get; set; }

    [Column(columnName: "is_active"), NotNull]
    public bool IsActive { get; set; } = true;

    [Column(columnName: "must_change_password"), NotNull]
    public bool MustChangePassword { get; set; } = false;
}