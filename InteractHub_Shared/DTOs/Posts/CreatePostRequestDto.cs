using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace InteractHub_Shared.DTOs.Posts;

public sealed class CreatePostRequestDto
{
    [StringLength(20000)]
    public string? Content { get; set; }

    public IFormFile? MediaFile { get; set; }
}

