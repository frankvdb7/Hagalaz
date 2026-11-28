using System.IO;
using Hagalaz.Cache.Abstractions.Model;

namespace Hagalaz.Cache.Abstractions
{
    /// <summary>
    /// Defines the contract for a high-level API to interact with the game cache,
    /// providing methods for reading, writing, and managing cache files.
    /// </summary>
    /// <remarks>
    /// Same-instance writes are serialized with single-member reads and reference-table lookups. <see cref="ReplaceArchiveMember"/>
    /// and <see cref="TryReplaceContainer(int, int, byte[], IContainer)"/> keep that boundary across the read, rebuild or comparison, and write. This does not make
    /// <see cref="ReadArchive(int, int)"/>, <see cref="ReadContainer(int, int)"/>, or composed range and inspection
    /// workflows atomic with concurrent writes; they do not hold that exclusion across their complete read and decode sequence.
    /// Callers that require operation-wide consistency must coordinate those operations separately.
    /// </remarks>
    public interface ICacheAPI
    {
        /// <summary>
        /// Gets the identifier of a file within a cache index by its name hash.
        /// </summary>
        /// <param name="indexId">The identifier of the index (cache) to search within.</param>
        /// <param name="fileName">The name of the file to find.</param>
        /// <returns>The file's identifier, or -1 if no file with the given name is found.</returns>
        int GetFileId(int indexId, string fileName);

        /// <summary>
        /// Gets the total number of files in a specified cache index.
        /// </summary>
        /// <param name="indexId">The identifier of the index (cache) to count files in.</param>
        /// <returns>The total number of files in the index.</returns>
        int GetFileCount(int indexId);

        /// <summary>
        /// Gets the number of member files (sub-files) within an archive.
        /// </summary>
        /// <param name="indexId">The identifier of the index (cache) containing the archive.</param>
        /// <param name="fileId">The identifier of the archive file.</param>
        /// <returns>The number of member files in the specified archive.</returns>
        int GetFileCount(int indexId, int fileId);

        /// <summary>
        /// Reads the reference table for a specific cache index.
        /// </summary>
        /// <param name="indexId">The identifier of the index whose reference table is to be read.</param>
        /// <returns>The decoded <see cref="IReferenceTable"/> for the specified index.</returns>
        IReferenceTable ReadReferenceTable(int indexId);

        /// <summary>
        /// Reads a file from the cache and decodes it into a container.
        /// </summary>
        /// <param name="indexId">The identifier of the index from which to read.</param>
        /// <param name="fileId">The identifier of the file to read.</param>
        /// <returns>A decoded <see cref="IContainer"/> containing the file's data.</returns>
        IContainer ReadContainer(int indexId, int fileId);

        /// <summary>
        /// Reads an archive file from the cache and decodes it.
        /// </summary>
        /// <param name="indexId">The identifier of the index containing the archive.</param>
        /// <param name="fileId">The identifier of the archive file to read.</param>
        /// <returns>A decoded <see cref="IArchive"/> with its member file entries populated.</returns>
        IArchive ReadArchive(int indexId, int fileId);

        /// <summary>
        /// Reads a single member file from within an archive in the cache.
        /// </summary>
        /// <param name="indexId">The identifier of the index containing the archive.</param>
        /// <param name="fileId">The identifier of the archive file.</param>
        /// <param name="subFileId">The physical position of the member within the archive (<c>IReferenceTableChildEntry.Index</c>), not its member ID; resolve sparse member IDs through the reference table first.</param>
        /// <returns>A <see cref="MemoryStream"/> containing the data of the requested member file.</returns>
        MemoryStream Read(int indexId, int fileId, int subFileId);

        /// <summary>
        /// Reads a file from the cache, decrypting it using the provided XTEA keys.
        /// </summary>
        /// <param name="indexId">The identifier of the index from which to read.</param>
        /// <param name="fileId">The identifier of the file to read.</param>
        /// <param name="xteaKeys">The set of four integer keys used for XTEA decryption.</param>
        /// <returns>A decoded <see cref="IContainer"/> containing the decrypted file data.</returns>
        /// <exception cref="System.ArgumentNullException">Thrown if <paramref name="xteaKeys"/> is null.</exception>
        /// <exception cref="System.ArgumentException">Thrown if <paramref name="xteaKeys"/> does not contain exactly four keys.</exception>
        IContainer ReadContainer(int indexId, int fileId, int[] xteaKeys);

        /// <summary>
        /// Reads the raw, compressed data of a file from the cache into a memory stream.
        /// </summary>
        /// <param name="indexId">The identifier of the index from which to read.</param>
        /// <param name="fileId">The identifier of the file to read.</param>
        /// <returns>A <see cref="MemoryStream"/> containing the raw file data.</returns>
        MemoryStream Read(int indexId, int fileId);

        /// <summary>
        /// Writes a data container to an existing archive in the cache. Its reference-table entry must already exist because this operation does not supply child-member mappings.
        /// </summary>
        /// <param name="indexId">The identifier of the index to write to.</param>
        /// <param name="fileId">The identifier of the file to write.</param>
        /// <param name="container">The container holding the data to be written.</param>
        /// <exception cref="IOException">Thrown if the archive has no existing reference-table entry.</exception>
        void Write(int indexId, int fileId, IContainer container);

        /// <summary>
        /// Writes <paramref name="replacement"/> only if the file's decoded data still equals <paramref name="expected"/>, comparing
        /// and writing under the cache's write boundary. Use it whenever a write is derived from the file's current contents: build
        /// the replacement from a <see cref="ReadContainer(int, int)"/> without holding anything, then read, rebuild and try again
        /// when this returns <c>false</c>, so that concurrent changes are never lost.
        /// </summary>
        /// <param name="indexId">The identifier of the index containing the file.</param>
        /// <param name="fileId">The identifier of the file; its reference-table entry must already exist.</param>
        /// <param name="expected">The decoded data the replacement was built from.</param>
        /// <param name="replacement">The container to write.</param>
        /// <returns><c>true</c> when the replacement was written; <c>false</c> when another write changed the file first or the stored file can no longer be read.</returns>
        bool TryReplaceContainer(int indexId, int fileId, byte[] expected, IContainer replacement);

        /// <summary>
        /// <see cref="TryReplaceContainer(int, int, byte[], IContainer)"/> for an XTEA-protected file: the stored file is read with
        /// <paramref name="xteaKeys"/> to compare, and the replacement is written encrypted with them.
        /// </summary>
        /// <param name="indexId">The identifier of the index containing the file.</param>
        /// <param name="fileId">The identifier of the file; its reference-table entry must already exist.</param>
        /// <param name="expected">The decoded data the replacement was built from.</param>
        /// <param name="replacement">The container to write.</param>
        /// <param name="xteaKeys">Four keys, not all zero.</param>
        /// <returns><c>true</c> when the replacement was written; <c>false</c> when another write changed the file first or it cannot be read with these keys.</returns>
        /// <exception cref="System.ArgumentException">Thrown if the keys are not four values or are all zero; nothing is read or written.</exception>
        bool TryReplaceContainer(int indexId, int fileId, byte[] expected, IContainer replacement, int[] xteaKeys);

        /// <summary>
        /// Replaces one member of an archive and persists the rebuilt archive while holding the cache's write boundary.
        /// </summary>
        /// <param name="indexId">The identifier of the index containing the archive.</param>
        /// <param name="fileId">The archive identifier.</param>
        /// <param name="archiveEntryId">The member identifier from the reference table.</param>
        /// <param name="replacement">The replacement member bytes.</param>
        void ReplaceArchiveMember(int indexId, int fileId, int archiveEntryId, System.ReadOnlyMemory<byte> replacement);

        /// <summary>Appends a persisted member copy after the last mapped member, allocating and writing under the cache write lock.</summary>
        /// <param name="indexId">The source and destination index.</param>
        /// <param name="sourceFileId">The source archive ID.</param>
        /// <param name="sourceEntryId">The source member ID.</param>
        /// <param name="archiveMemberLimit">The exclusive member ID limit; starts a new archive when reached.</param>
        (int FileId, int EntryId) AppendArchiveMemberCopy(int indexId, int sourceFileId, int sourceEntryId, int archiveMemberLimit);

        /// <summary>
        /// Writes raw, already-encoded file bytes while invalidating local cached state affected by the target.
        /// Container versions and reference-table metadata are not updated.
        /// </summary>
        /// <param name="indexId">The target index identifier.</param>
        /// <param name="fileId">The target file identifier.</param>
        /// <param name="data">The raw file bytes to write.</param>
        void WriteRawFile(int indexId, int fileId, MemoryStream data);

        /// <summary>
        /// Copies raw, already-encoded file bytes while invalidating local cached state affected by the target.
        /// Container versions and reference-table metadata are not updated.
        /// </summary>
        /// <param name="indexId">The target index identifier.</param>
        /// <param name="fileId">The target file identifier.</param>
        /// <param name="sourceIndexId">The source index identifier.</param>
        /// <param name="sourceFileId">The source file identifier.</param>
        void CopyRawFile(int indexId, int fileId, int sourceIndexId, int sourceFileId);

        /// <summary>
        /// Computes the <see cref="IChecksumTable"/> for the entire cache.
        /// </summary>
        /// <returns>The generated <see cref="IChecksumTable"/>.</returns>
        IChecksumTable CreateChecksumTable();
    }
}
