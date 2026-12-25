using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Hagalaz.Cache.Abstractions;
using Hagalaz.Cache.Abstractions.Types;
using Hagalaz.Cache.Types;
using Hagalaz.Cache.Types.Data;
using Hagalaz.Services.Cache.Features.Rendering;
using Hagalaz.Services.Cache.Features.Shared;
using Hagalaz.Services.Cache.Features.Types.Dtos;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using static Hagalaz.Services.Cache.Features.Types.TypeQueryUtilities;

namespace Hagalaz.Services.Cache.Features.Types;

public static class SpriteDefinitionsEndpoints
{
    public static IEndpointRouteBuilder MapSpriteDefinitionsEndpoints(this IEndpointRouteBuilder types)
    {
        types.MapGet("/sprites/{id:int}", GetSpriteType).WithSummary("Get a sprite definition").Produces<GetSpriteDefinitionDto>();
        types.MapGet("/sprites/{id:int}/image", GetSpriteTypeImage).WithSummary("Render a sprite frame as PNG").Produces<Stream>(StatusCodes.Status200OK, "image/png");
        types.MapGet("/sprites/range", GetSpriteTypeRange).WithSummary("List sprite definitions in a range").Produces<GetSpriteDefinitionDto[]>();
        types.MapGet("/sprites/search", SearchSpriteTypes).WithSummary("Search sprites by name or ID").Produces<SearchDefinitionsDto<GetSpriteDefinitionDto>>();
        types.MapPost("/sprites/{id:int}/image", ReplaceSpriteImage).WithSummary("Replace a sprite frame image").Produces<ReplaceSpriteImageResultDto>();
        return types;
    }

    private static IResult GetSpriteType(int id, ITypeProvider<ISpriteType> provider) =>
        TypedResults.Ok(MapSprite(provider.Get(id)));

    private static IResult GetSpriteTypeImage(int id, int? frame, ITypeProvider<ISpriteType> provider)
    {
        var sprite = provider.Get(id);
        var frameIndex = frame ?? 0;
        if (frameIndex < 0 || frameIndex >= sprite.Frames.Count)
        {
            return TypedResults.BadRequest(EndpointErrors.Validation($"frame must be between 0 and {sprite.Frames.Count - 1}."));
        }

        var png = CacheImageCodec.EncodeArgbPng(sprite.Frames[frameIndex].Pixels.Span, sprite.Width, sprite.Height);
        return TypedResults.File(png, "image/png", $"sprite-{id}-frame-{frameIndex}.png");
    }

    private static IResult GetSpriteTypeRange(int startId, int endIdExclusive, ITypeProvider<ISpriteType> provider)
    {
        var error = ValidateRange(startId, endIdExclusive, provider.ArchiveSize);
        return error ?? TypedResults.Ok(provider.GetRange(startId, endIdExclusive).Select(MapSprite).ToArray());
    }

    private static IResult SearchSpriteTypes(string? query, int offset, int limit, ITypeProvider<ISpriteType> provider, ICacheAPI cache)
    {
        var error = ValidateSearch(query, offset, limit, provider.ArchiveSize, requireQuery: false);
        if (error is not null) return error;

        var matchingIds = cache.ReadReferenceTable(new SpriteTypeData().IndexId).Entries
            .Select(entry => entry.Key)
            .Where(id => string.IsNullOrWhiteSpace(query)
                || id.ToString().Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var pageIds = matchingIds.Skip(offset).Take(limit).ToArray();
        var page = pageIds.Select(id => MapSprite(provider.Get(id))).ToArray();

        return TypedResults.Ok(new SearchDefinitionsDto<GetSpriteDefinitionDto>(query ?? string.Empty, matchingIds.Length, offset, limit, page));
    }

    private static GetSpriteDefinitionDto MapSprite(ISpriteType sprite) =>
        new(sprite.Id, sprite.Width, sprite.Height, sprite.Frames.Count);

    private static async Task<IResult> ReplaceSpriteImage(
        int id,
        HttpRequest request,
        TypeMutator<ISpriteType> sprites)
    {
        if (id < 0)
        {
            return TypedResults.BadRequest(EndpointErrors.Validation("id must be greater than or equal to 0."));
        }

        await using var input = await ReadImageRequestStreamAsync(request);
        if (input.Length == 0)
        {
            return TypedResults.BadRequest(EndpointErrors.Validation("Request body/form file is empty."));
        }

        var (width, height, frames) = CacheImageCodec.DecodeSpriteFrames(input.ToArray());
        var sprite = new SpriteType(id, width, height, frames);

        var result = sprites.Replace(id, sprite);
        if (result.IsFailed) return EndpointErrors.TypeMutationFailure(result, "sprite", id);

        return TypedResults.Ok(new ReplaceSpriteImageResultDto(
            Operation: "sprite-image-replaced",
            Type: "sprite",
            Id: id,
            Width: sprite.Width,
            Height: sprite.Height,
            FrameCount: sprite.Frames.Count));
    }

    /// <summary>Reads the uploaded image from a multipart <c>file</c> field, the first uploaded file, or the raw body.</summary>
    internal static async Task<MemoryStream> ReadImageRequestStreamAsync(HttpRequest request)
    {
        var stream = new MemoryStream();

        if (request.HasFormContentType)
        {
            var form = await request.ReadFormAsync(request.HttpContext.RequestAborted);
            var file = form.Files.GetFile("file") ?? (form.Files.Count > 0 ? form.Files[0] : null);
            if (file is not null)
            {
                await file.CopyToAsync(stream, request.HttpContext.RequestAborted);
                stream.Position = 0;
                return stream;
            }
        }

        await request.Body.CopyToAsync(stream, request.HttpContext.RequestAborted);
        stream.Position = 0;
        return stream;
    }
}
