
using System;
using System.Collections.Generic;

namespace Crescendo
{
    public class PlaylistManager
    {
        private readonly Random _random = new Random();

        public List<Song> Songs { get; } = new List<Song>();
        public List<Playlist> Playlists { get; } = new List<Playlist>();
        public List<Song> PlaybackOrder { get; private set; } = new List<Song>();

        public Song? CurrentSong { get; private set; }
        public Playlist? CurrentPlaylist { get; private set; }
        public int CurrentSongIndex { get; private set; } = -1;
        public bool IsShuffleEnabled { get; private set; } = false;

        public bool AddSong(Song song)
        {
            if (Songs.Exists(existingSong =>
                existingSong.FilePath == song.FilePath))
            {
                return false;
            }

            Songs.Add(song);
            UpdatePlaybackOrder();
            return true;
        }

        public Playlist? CreatePlaylist(string name)
        {
            if (string.IsNullOrWhiteSpace(name) ||
                Playlists.Exists(playlist => playlist.Name == name))
            {
                return null;
            }

            Playlist newPlaylist = new Playlist(name);
            Playlists.Add(newPlaylist);

            return newPlaylist;
        }

        public bool RenamePlaylist(Playlist playlist, string newName)
        {
            if (!Playlists.Contains(playlist) ||
                string.IsNullOrWhiteSpace(newName) ||
                Playlists.Exists(existingPlaylist =>
                    existingPlaylist != playlist &&
                    existingPlaylist.Name == newName))
            {
                return false;
            }

            playlist.Name = newName;
            return true;
        }

        public bool RemovePlaylist(Playlist playlist)
        {
            if (!Playlists.Remove(playlist))
            {
                return false;
            }

            if (CurrentPlaylist == playlist)
            {
                CurrentPlaylist = null;
                UpdatePlaybackOrder();
            }

            return true;
        }

        public bool AddSongToPlaylist(Playlist playlist, Song song)
        {
            if (!Playlists.Contains(playlist) ||
                !Songs.Contains(song) ||
                playlist.Songs.Exists(existingSong =>
                    existingSong.FilePath == song.FilePath))
            {
                return false;
            }

            playlist.Songs.Add(song);

            if (CurrentPlaylist == playlist)
            {
                UpdatePlaybackOrder();
            }

            return true;
        }

        public void RemoveSongFromPlaylist(Playlist playlist, Song song)
        {
            if (!Playlists.Contains(playlist))
            {
                return;
            }

            playlist.Songs.RemoveAll(existingSong =>
                existingSong.FilePath == song.FilePath);

            if (CurrentPlaylist == playlist)
            {
                UpdatePlaybackOrder();
            }
        }

        public void RemoveSongFromLibrary(Song song)
        {
            Songs.RemoveAll(existingSong =>
                existingSong.FilePath == song.FilePath);

            foreach (Playlist playlist in Playlists)
            {
                playlist.Songs.RemoveAll(existingSong =>
                    existingSong.FilePath == song.FilePath);
            }

            if (CurrentSong?.FilePath == song.FilePath)
            {
                CurrentSong = null;
            }

            UpdatePlaybackOrder();
        }

        public void SetCurrentPlaylist(Playlist? playlist)
        {
            if (playlist != null && !Playlists.Contains(playlist))
            {
                return;
            }

            if (CurrentPlaylist == playlist)
            {
                return;
            }

            CurrentPlaylist = playlist;
            UpdatePlaybackOrder();
        }

        public void SetCurrentSong(Song? song)
        {
            CurrentSong = song;

            CurrentSongIndex = PlaybackOrder.FindIndex(existingSong =>
                existingSong.FilePath == song?.FilePath);
        }

        public void SetCurrentSongIndex(int index)
        {
            if (index >= 0 && index < PlaybackOrder.Count)
            {
                CurrentSongIndex = index;
            }
        }

        public void MoveToNextSong()
        {
            if (PlaybackOrder.Count == 0)
            {
                return;
            }

            if (CurrentSongIndex < 0 ||
                CurrentSongIndex >= PlaybackOrder.Count - 1)
            {
                CurrentSongIndex = 0;
            }
            else
            {
                CurrentSongIndex++;
            }
        }

        public void MoveToPreviousSong()
        {
            if (PlaybackOrder.Count == 0)
            {
                return;
            }

            if (CurrentSongIndex <= 0 ||
                CurrentSongIndex >= PlaybackOrder.Count)
            {
                CurrentSongIndex = PlaybackOrder.Count - 1;
            }
            else
            {
                CurrentSongIndex--;
            }
        }

        public void ToggleShuffle()
        {
            IsShuffleEnabled = !IsShuffleEnabled;
            UpdatePlaybackOrder();
        }

        public void UpdatePlaybackOrder()
        {
            List<Song> newOrder = CurrentPlaylist == null
                ? new List<Song>(Songs)
                : new List<Song>(CurrentPlaylist.Songs);

            if (IsShuffleEnabled)
            {
                List<Song> remainingSongs = new List<Song>(newOrder);

                if (CurrentSong != null &&
    newOrder.Exists(song =>
        song.FilePath == CurrentSong.FilePath))
                {
                    remainingSongs.RemoveAll(song =>
                        song.FilePath == CurrentSong.FilePath);

                    for (int i = remainingSongs.Count - 1; i > 0; i--)
                    {
                        int j = _random.Next(i + 1);

                        Song temp = remainingSongs[i];
                        remainingSongs[i] = remainingSongs[j];
                        remainingSongs[j] = temp;
                    }

                    newOrder = new List<Song> { CurrentSong };
                    newOrder.AddRange(remainingSongs);
                }
                else
                {
                    for (int i = newOrder.Count - 1; i > 0; i--)
                    {
                        int j = _random.Next(i + 1);

                        Song temp = newOrder[i];
                        newOrder[i] = newOrder[j];
                        newOrder[j] = temp;
                    }
                }
            }

            PlaybackOrder = newOrder;

            CurrentSongIndex = PlaybackOrder.FindIndex(song =>
                song.FilePath == CurrentSong?.FilePath);
        }
    }
}
