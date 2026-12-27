namespace Crescendo
{
    public class Playlist
    {
        public string Name { get; set; }
        public List<Song> Songs { get; set; }

        public Playlist(string name)
        {
            Name = name;
            Songs = new List<Song>();
        }
    }
}