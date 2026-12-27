
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using NAudio.Wave;

namespace Crescendo
{
    public partial class Form1 : Form
    {
        private IWavePlayer? outputDevice;
        private AudioFileReader? audioFile;
        private readonly Random _random = new Random();

        private List<Song> songs = new List<Song>();
        private List<Playlist> playlists = new List<Playlist>();
        private Song? currentSong;
        private List<Song> playbackOrder = new List<Song>();
        private int currentSongIndex = -1;
        private bool isShuffleEnabled = false;
        private string? playbackSourceKey;
        private bool isManualStop = false;
       

        private string GetPlaybackSourceKey()
        {
            if (playlistSongsListBox.SelectedItem is Song ||
                (songListBox.SelectedItem is not Song &&
                 playlistListBox.SelectedItem is Playlist selectedPlaylist))
            {
                if (playlistListBox.SelectedItem is Playlist playlist)
                {
                    return "playlist:" + playlist.Name;
                }
            }

            return "library";
        }



        private List<Song> GetCurrentSongs()
        {
            if (playlistSongsListBox.SelectedItem is Song ||
                (songListBox.SelectedItem is not Song &&
                 playlistListBox.SelectedItem is Playlist selectedPlaylist))
            {
                if (playlistListBox.SelectedItem is Playlist playlist)
                {
                    return new List<Song>(playlist.Songs);
                }
            }

            return new List<Song>(songs);
        }


        private void UpdatePlaybackOrder()
        {
            playbackOrder = GetCurrentSongs();

            if (isShuffleEnabled)
            {
                for (int i = playbackOrder.Count - 1; i > 0; i--)
                {
                    int j = _random.Next(i + 1);

                    Song temp = playbackOrder[i];
                    playbackOrder[i] = playbackOrder[j];
                    playbackOrder[j] = temp;
                }
            }

            currentSongIndex = playbackOrder.FindIndex(
                song => song.FilePath == currentSong?.FilePath);

            playbackSourceKey = GetPlaybackSourceKey();
        }

        private void PlaySongFromOrder()
        {
            if (playbackOrder.Count == 0)
            {
                return;
            }

            if (currentSongIndex < 0 || currentSongIndex >= playbackOrder.Count)
            {
                currentSongIndex = 0;
            }

            Song selectedSong = playbackOrder[currentSongIndex];

            if (playbackSourceKey != null && playbackSourceKey.StartsWith("playlist:"))
            {
                playlistSongsListBox.SelectedItem = selectedSong;
            }
            else
            {
                songListBox.SelectedItem = selectedSong;
            }

            PlaySong();
        }

        private void playbackTimer_Tick(object sender, EventArgs e)
        {
            if (audioFile == null || audioFile.TotalTime.TotalSeconds <= 0)
            {
                return;
            }

            currentTimeLabel.Text = audioFile.CurrentTime.ToString(@"mm\:ss");
            durationLabel.Text = audioFile.TotalTime.ToString(@"mm\:ss");

            double progress = audioFile.CurrentTime.TotalSeconds / audioFile.TotalTime.TotalSeconds;
            progressFillPanel.Width = (int)(progressBarPanel.Width * progress);
        }

        public Form1()
        {
            InitializeComponent();
            playlistListBox.MouseDown += playlistListBox_MouseDown;
            songListBox.DisplayMember = nameof(Song.DisplayName);
            playlistSongsListBox.DisplayMember = nameof(Song.DisplayName);
            playlistListBox.DisplayMember = nameof(Playlist.Name);
        }

        private void loadMusicButton_Click(object sender, EventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "Music Files|*.mp3;*.wav;*.flac|All Files|*.*";

            if (openFileDialog.ShowDialog() == DialogResult.OK)
            {
                string selectedFilePath = openFileDialog.FileName;
                string songName = Path.GetFileNameWithoutExtension(selectedFilePath);

                string title = songName;
                string artist = "Unknown";
                string album = "Unknown";

                try
                {
                    using (TagLib.File file = TagLib.File.Create(selectedFilePath))
                    {
                        title = file.Tag.Title ?? songName;
                        artist = file.Tag.FirstPerformer ?? "Unknown";
                        album = file.Tag.Album ?? "Unknown";
                    }
                }
                catch
                {
                    // Keep the default information if the metadata cannot be read.
                }

                Song song = new Song(selectedFilePath, songName, title, artist, album);

                if (!songs.Exists(existingSong => existingSong.FilePath == selectedFilePath))
                {
                    songs.Add(song);
                    songListBox.Items.Add(song);

                    UpdatePlaybackOrder();
                }
            }
        }

        private void playButton_Click(object sender, EventArgs e)
        {
            PlaySong();
        }

        private void PlaySong()
        {
            Song? selectedSong = null;

            if (songListBox.SelectedItem is Song librarySong)
            {
                selectedSong = librarySong;
            }
            else if (playlistSongsListBox.SelectedItem is Song playlistSong)
            {
                selectedSong = playlistSong;
            }
            else if (playlistListBox.SelectedItem is Playlist selectedPlaylist)
            {
                UpdatePlaybackOrder();

                if (playbackOrder.Count > 0)
                {
                    currentSongIndex = 0;
                    selectedSong = playbackOrder[currentSongIndex];
                    playlistSongsListBox.SelectedItem = selectedSong;
                }
            }

            if (selectedSong == null)
            {
                MessageBox.Show("Please select a song to play.");
                return;
            }

            // The rest of your existing playback code continues here.

            string sourceKey = GetPlaybackSourceKey();

            if (playbackSourceKey != sourceKey || playbackOrder.Count == 0)
            {
                UpdatePlaybackOrder();
            }

            int selectedIndex = playbackOrder.FindIndex(
                song => song.FilePath == selectedSong.FilePath);

            if (selectedIndex == -1)
            {
                UpdatePlaybackOrder();

                selectedIndex = playbackOrder.FindIndex(
                    song => song.FilePath == selectedSong.FilePath);
            }

            if (selectedIndex == -1)
            {
                return;
            }

            currentSongIndex = selectedIndex;

            if (currentSong?.FilePath != selectedSong.FilePath)
            {
                isManualStop = true;

                if (outputDevice != null)
                {
                    WaveOut oldOutputDevice = (WaveOut)outputDevice;
                    outputDevice = null;

                    oldOutputDevice.Stop();
                    oldOutputDevice.Dispose();
                }

                audioFile?.Dispose();
                audioFile = null;

                WaveOut newOutputDevice = new WaveOut();
                newOutputDevice.PlaybackStopped += OutputDevice_PlaybackStopped;
                outputDevice = newOutputDevice;

                audioFile = new AudioFileReader(selectedSong.FilePath);
                outputDevice.Init(audioFile);

                currentSong = selectedSong;

                currentSongLabel.Text = "Now Playing: " + selectedSong.DisplayName;
                artistLabel.Text = "Artist: " + selectedSong.Artist;
                albumLabel.Text = "Album: " + selectedSong.Album;

                isManualStop = false;
            }

            outputDevice.Play();
            playbackTimer.Start();
        }

        private void pauseButton_Click(object sender, EventArgs e)
        {
            if (outputDevice != null)
            {
                outputDevice.Pause();
                playbackTimer.Stop();
            }
        }

        private void stopbutton_Click(object sender, EventArgs e)
        {
            isManualStop = true;

            playbackTimer.Stop();

            outputDevice?.Stop();
            outputDevice?.Dispose();
            outputDevice = null;

            audioFile?.Dispose();
            audioFile = null;

            currentSong = null;

            currentTimeLabel.Text = "00:00";
            progressFillPanel.Width = 1;
        }

        private void addToPlaylistButton_Click(object sender, EventArgs e)
        {
            if (songListBox.SelectedItem is not Song selectedSong)
            {
                MessageBox.Show("Please select a song first.");
                return;
            }

            if (playlistListBox.SelectedItem is not Playlist selectedPlaylist)
            {
                MessageBox.Show("Please select a playlist first.");
                return;
            }

            bool alreadyAdded = selectedPlaylist.Songs.Exists(
                song => song.FilePath == selectedSong.FilePath);

            if (alreadyAdded)
            {
                MessageBox.Show("This song is already in the selected playlist.");
                return;
            }

            selectedPlaylist.Songs.Add(selectedSong);
            playlistSongsListBox.Items.Add(selectedSong);

            UpdatePlaybackOrder();
        }

        private void createPlaylistButton_Click(object sender, EventArgs e)
        {
            string playlistName = Microsoft.VisualBasic.Interaction.InputBox(
                "Enter a name for your playlist:",
                "New Playlist",
                "Playlist 1");

            if (string.IsNullOrWhiteSpace(playlistName))
            {
                return;
            }

            playlistName = playlistName.Trim();

            if (playlists.Exists(playlist => playlist.Name == playlistName))
            {
                MessageBox.Show("A playlist with that name already exists.");
                return;
            }

            Playlist newPlaylist = new Playlist(playlistName);

            playlists.Add(newPlaylist);
            playlistListBox.Items.Add(newPlaylist);
        }


        private void playlistListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            playlistSongsListBox.Items.Clear();

            if (playlistListBox.SelectedItem is not Playlist selectedPlaylist)
            {
                UpdatePlaybackOrder();
                return;
            }

            songListBox.ClearSelected();

            foreach (Song song in selectedPlaylist.Songs)
            {
                playlistSongsListBox.Items.Add(song);
            }

            UpdatePlaybackOrder();
        }


        private void removeFromPlaylistButton_Click(object sender, EventArgs e)
        {
            if (playlistSongsListBox.SelectedItem is Song selectedSong)
            {
                if (playlistListBox.SelectedItem is not Playlist selectedPlaylist)
                {
                    MessageBox.Show("Please select a playlist first.");
                    return;
                }

                selectedPlaylist.Songs.RemoveAll(
                    song => song.FilePath == selectedSong.FilePath);

                playlistSongsListBox.Items.Remove(selectedSong);

                UpdatePlaybackOrder();
                return;
            }

            if (songListBox.SelectedItem is Song librarySong)
            {
                DialogResult result = MessageBox.Show(
                    "Remove this song from the library and all playlists? The audio file on your computer will not be deleted.",
                    "Remove Song",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (result == DialogResult.Yes)
                {
                    songListBox.Items.Remove(librarySong);

                    songs.RemoveAll(
                        song => song.FilePath == librarySong.FilePath);

                    foreach (Playlist playlist in playlists)
                    {
                        playlist.Songs.RemoveAll(
                            song => song.FilePath == librarySong.FilePath);
                    }

                    playlistSongsListBox.Items.Remove(librarySong);

                    UpdatePlaybackOrder();
                }

                return;
            }

            if (playlistListBox.SelectedItem is Playlist playlistToRemove)
            {
                DialogResult result = MessageBox.Show(
                    "Are you sure you want to remove this playlist?",
                    "Remove Playlist",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (result == DialogResult.Yes)
                {

                    playlists.Remove(playlistToRemove);
                    playlistListBox.Items.Remove(playlistToRemove);

                    playlistSongsListBox.Items.Clear();

                    if (playlistListBox.SelectedItem is Playlist remainingPlaylist)
                    {
                        foreach (Song song in remainingPlaylist.Songs)
                        {
                            playlistSongsListBox.Items.Add(song);
                        }
                    }

                    UpdatePlaybackOrder();

                }

                return;
            }

            MessageBox.Show("Please select a song or playlist to remove.");
        }

        private void playlistSongsListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (playlistSongsListBox.SelectedItem is Song)
            {
                songListBox.ClearSelected();
                UpdatePlaybackOrder();
            }
        }

        private void songListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (songListBox.SelectedItem is Song)
            {
                playlistSongsListBox.ClearSelected();
                UpdatePlaybackOrder();
            }
        }



        private void renamePlaylistButton_Click(object sender, EventArgs e)
        {
            if (playlistListBox.SelectedItem is not Playlist selectedPlaylist)
            {
                MessageBox.Show("Please select a playlist to rename.");
                return;
            }

            string oldName = selectedPlaylist.Name;

            string newName = Microsoft.VisualBasic.Interaction.InputBox(
                "Enter the new playlist name:",
                "Rename Playlist",
                oldName);

            if (string.IsNullOrWhiteSpace(newName))
            {
                return;
            }

            newName = newName.Trim();

            if (oldName == newName)
            {
                return;
            }

            if (playlists.Exists(playlist => playlist.Name == newName))
            {
                MessageBox.Show("A playlist with that name already exists.");
                return;
            }

            int selectedIndex = playlistListBox.SelectedIndex;

            selectedPlaylist.Name = newName;

            playlistListBox.BeginUpdate();

            playlistListBox.Items.RemoveAt(selectedIndex);
            playlistListBox.Items.Insert(selectedIndex, selectedPlaylist);

            playlistListBox.SelectedIndex = selectedIndex;

            playlistListBox.EndUpdate();

            if (playbackSourceKey == "playlist:" + oldName)
            {
                playbackSourceKey = "playlist:" + newName;
            }

            UpdatePlaybackOrder();
        }


        private void shuffleButton_Click(object sender, EventArgs e)
        {
            if (songListBox.Items.Count == 0)
            {
                MessageBox.Show("Please load some songs first.");
                return;
            }

            isShuffleEnabled = !isShuffleEnabled;

            UpdatePlaybackOrder();

            shuffleButton.Text = "🔀";
            shuffleButton.UseVisualStyleBackColor = false;

            if (isShuffleEnabled)
            {
                shuffleButton.BackColor = System.Drawing.Color.LightSkyBlue;
            }
            else
            {
                shuffleButton.BackColor = System.Drawing.Color.FromArgb(10, 10, 14);
            }
        }

        private void previousButton_Click(object sender, EventArgs e)
        {
            if (playbackOrder.Count == 0)
            {
                UpdatePlaybackOrder();
            }

            if (playbackOrder.Count == 0)
            {
                return;
            }

            if (currentSongIndex <= 0)
            {
                currentSongIndex = playbackOrder.Count - 1;
            }
            else
            {
                currentSongIndex--;
            }

            PlaySongFromOrder();
        }

        private void nextButton_Click(object sender, EventArgs e)
        {
            if (playbackOrder.Count == 0)
            {
                UpdatePlaybackOrder();
            }

            if (playbackOrder.Count == 0)
            {
                return;
            }

            if (currentSongIndex >= playbackOrder.Count - 1)
            {
                currentSongIndex = 0;
            }
            else
            {
                currentSongIndex++;
            }

            PlaySongFromOrder();
        }

        private void OutputDevice_PlaybackStopped(object? sender, StoppedEventArgs e)
        {
            if (isManualStop || IsDisposed || !IsHandleCreated ||
                !ReferenceEquals(sender, outputDevice))
            {
                return;
            }

            BeginInvoke(new Action(() =>
            {
                if (IsDisposed || isManualStop ||
                    !ReferenceEquals(sender, outputDevice))
                {
                    return;
                }

                if (e.Exception != null)
                {
                    MessageBox.Show("Playback error: " + e.Exception.Message);
                    return;
                }

                if (playbackOrder.Count == 0)
                {
                    return;
                }

                currentSongIndex++;

                if (currentSongIndex >= playbackOrder.Count)
                {
                    currentSongIndex = 0;
                }

                PlaySongFromOrder();
            }));
        }
        private void playlistListBox_MouseDown(object sender, MouseEventArgs e)
        {
            int clickedIndex = playlistListBox.IndexFromPoint(e.Location);

            if (clickedIndex != ListBox.NoMatches &&
                clickedIndex == playlistListBox.SelectedIndex)
            {
                playlistSongsListBox.Items.Clear();
            }
        }


    }
}
