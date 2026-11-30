using SpaceSharp.Models;
using SpaceSharp.Util;

namespace SpaceSharp.Services;

/// <summary>The facts the map's hover card works out about the item under the pointer.</summary>
public static class HoverFacts
{
    /// <summary>A folder with more files than this is not summed by type: the card must open without a pause.</summary>
    public const int TopCategoryFileLimit = 250_000;

    /// <summary>The file type with the most bytes under a folder.</summary>
    /// <param name="folder">The folder whose descendant files are summed; hard link duplicates are not counted.</param>
    /// <param name="measure">Which size each file contributes.</param>
    /// <returns>The type with the largest total, or null when the folder holds no bytes or more than <see cref="TopCategoryFileLimit"/> files.</returns>
    public static FileCategory? TopCategory(FsNode folder, SizeMeasure measure)
    {
        if (folder.FileCount <= 0 || folder.FileCount > TopCategoryFileLimit)
        {
            return null;
        }

        long[] bytesPerCategory = new long[Enum.GetValues<FileCategory>().Length];
        foreach (FsNode file in folder.DescendantFiles())
        {
            if (!file.IsHardLinkDuplicate)
            {
                bytesPerCategory[(int)FileCategories.Categorize(file.Extension)] += file.SizeFor(measure);
            }
        }
        int largest = Array.IndexOf(bytesPerCategory, bytesPerCategory.Max());
        return bytesPerCategory[largest] > 0 ? (FileCategory)largest : null;
    }

    /// <summary>How many files a file shares its folder with, when it is the largest of them.</summary>
    /// <param name="file">A file of the tree; only the files directly in its folder are compared, not those in subfolders.</param>
    /// <param name="measure">Which size is compared.</param>
    /// <returns>The number of files in the folder, the file included, or null when another file is at least as large, the folder holds
    /// no other file, or the file is a hard link counted elsewhere.</returns>
    public static int? FilesWhereLargest(FsNode file, SizeMeasure measure)
    {
        if (file.IsDirectory || !file.IsReal || file.IsHardLinkDuplicate || file.Parent is not { } folder)
        {
            return null;
        }

        long size = file.SizeFor(measure);
        int files = 0;
        foreach (FsNode sibling in folder.Children)
        {
            if (sibling.IsDirectory || !sibling.IsReal)
            {
                continue;
            }
            files++;
            if (!ReferenceEquals(sibling, file) && sibling.SizeFor(measure) >= size)
            {
                return null;
            }
        }
        return files > 1 ? files : null;
    }
}
