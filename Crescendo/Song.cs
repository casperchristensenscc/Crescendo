namespace Crescendo
{
    public class Song
    {
        public string FilePath { get; set; }
        public string DisplayName { get; set; }
        public string Title { get; set; }
        public string Artist { get; set; }
        public string Album { get; set; }

        public Song(string filePath, string displayName, string title, string artist, string album)
        {
            FilePath = filePath;
            DisplayName = displayName;
            Title = title;
            Artist = artist;
            Album = album;
        }
    }
}