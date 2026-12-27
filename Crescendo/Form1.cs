using System;
using System.Windows.Forms;
using NAudio.Wave;
using System.Collections.Generic;
using System.IO;
namespace Crescendo
{
    public partial class Form1 : Form
    {
        private IWavePlayer? outputDevice;
        private AudioFileReader? audioFile;
        private readonly Random _random = new Random();
        // Stores the file path using the song name as the key.
        private Dictionary<string, Song> songs = new Dictionary<string, Song>();
        // Stores each playlist and the songs inside it.
        private Dictionary<string, List<string>> playlists = new Dictionary<string, List<string>>();
        private string? currentSongName;
        private List<string> playbackOrder = new List<string>();
        private int currentSongIndex = -1;
        private bool isShuffleEnabled = false;
        private string? playbackSourceKey;
        private bool isManualStop = false;

        private string GetPlaybackSourceKey()
        {
            // Tells the player whether it is using the library or a playlist.
            if (playlistListBox.SelectedItem is string selectedPlaylist)
            {
                return "playlist:" + selectedPlaylist;
            }

            return "library";
        }

        private List<string> GetCurrentSongs()
        {
            List<string> songPaths = new List<string>();

            // Get songs from the selected playlist, if there is one.
            if (playlistListBox.SelectedItem is string selectedPlaylist)
            {
                songPaths.AddRange(playlists[selectedPlaylist]);
            }
            else
            {
                // Otherwise, use all songs in the music library.
                songPaths.AddRange(songs.Keys);
            }

            return songPaths;
        }
        private void UpdatePlaybackOrder()
        {
            playbackOrder = GetCurrentSongs();

            // Mix the song order when shuffle is turned on.
            if (isShuffleEnabled)
            {
                for (int i = playbackOrder.Count - 1; i > 0; i--)
                {
                    int j = _random.Next(i + 1);

                    string temp = playbackOrder[i];
                    playbackOrder[i] = playbackOrder[j];
                    playbackOrder[j] = temp;
                }
            }

            currentSongIndex = playbackOrder.IndexOf(currentSongName ?? "");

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

            string selectedSongPath = playbackOrder[currentSongIndex];

            if (!songs.TryGetValue(selectedSongPath, out Song? selectedSong))
            {
                return;
            }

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

            // Update the time labels and progress bar while the song plays.
            currentTimeLabel.Text = audioFile.CurrentTime.ToString(@"mm\:ss");
            durationLabel.Text = audioFile.TotalTime.ToString(@"mm\:ss");

            double progress = audioFile.CurrentTime.TotalSeconds / audioFile.TotalTime.TotalSeconds;
            progressFillPanel.Width = (int)(progressBarPanel.Width * progress);
        }
        public Form1()
        {
            // Load the controls created by the Windows Forms Designer.
            InitializeComponent();

            songListBox.DisplayMember = nameof(Song.DisplayName);
            playlistSongsListBox.DisplayMember = nameof(Song.DisplayName);
            
        }

        private void loadMusicButton_Click(object sender, EventArgs e)
        {
            // Let the user choose a music file from the computer.
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "Music Files|*.mp3;*.wav;*.flac|All Files|*.*";

            if (openFileDialog.ShowDialog() == DialogResult.OK)
            {
                string selectedFilePath = openFileDialog.FileName;
                string songName = Path.GetFileNameWithoutExtension(selectedFilePath);

                string title = songName;
                string artist = "Unknown";
                string album = "Unknown";

                // Read the song information from its metadata.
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

                // Store the song using its full file path.
                Song song = new Song(selectedFilePath, songName, title, artist, album);

                if (!songs.ContainsKey(selectedFilePath))
                {
                    songs.Add(selectedFilePath, song);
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

            // Check whether the song was selected from a playlist or the library.
            if (playlistSongsListBox.SelectedItem is Song playlistSong)
            {
                selectedSong = playlistSong;
            }
            else if (songListBox.SelectedItem is Song librarySong)
            {
                selectedSong = librarySong;
            }

            if (selectedSong == null)
            {
                MessageBox.Show("Please select a song to play.");
                return;
            }

            string selectedSongPath = selectedSong.FilePath;
            string sourceKey = GetPlaybackSourceKey();

            if (playbackSourceKey != sourceKey || playbackOrder.Count == 0)
            {
                UpdatePlaybackOrder();
            }

            int selectedIndex = playbackOrder.IndexOf(selectedSongPath);

            if (selectedIndex == -1)
            {
                UpdatePlaybackOrder();
                selectedIndex = playbackOrder.IndexOf(selectedSongPath);
            }

            if (selectedIndex == -1)
            {
                return;
            }

            currentSongIndex = selectedIndex;

            if (currentSongName != selectedSongPath)
            {
                // Prevent the previous song from triggering automatic advancement.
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

                // Create a new output device and subscribe to its event.
                WaveOut newOutputDevice = new WaveOut();
                newOutputDevice.PlaybackStopped += OutputDevice_PlaybackStopped;
                outputDevice = newOutputDevice;

                audioFile = new AudioFileReader(selectedSongPath);
                outputDevice.Init(audioFile);

                currentSongName = selectedSongPath;

                currentSongLabel.Text = "Now Playing: " + selectedSong.DisplayName;
                artistLabel.Text = "Artist: " + selectedSong.Artist;
                albumLabel.Text = "Album: " + selectedSong.Album;

                isManualStop = false;
            }

            // Start the song and the timer that updates the progress bar.
            outputDevice.Play();
            playbackTimer.Start();
        }

        private void pauseButton_Click(object sender, EventArgs e)
        {
            // Pause the song without resetting its position.
            if (outputDevice != null)
            {
                outputDevice.Pause();
                playbackTimer.Stop();
            }
        }

        private void stopbutton_Click(object sender, EventArgs e)
        {
            // Prevent manual stopping from triggering automatic advancement.
            isManualStop = true;

            playbackTimer.Stop();

            outputDevice?.Stop();
            outputDevice?.Dispose();
            outputDevice = null;

            audioFile?.Dispose();
            audioFile = null;

            currentSongName = null;

            currentTimeLabel.Text = "00:00";
            progressFillPanel.Width = 1;
        }

        private void addToPlaylistButton_Click(object sender, EventArgs e)
        {
            // Add the selected library song to the selected playlist.
            if (songListBox.SelectedItem is not Song selectedSong)
            {
                MessageBox.Show("Please select a song first.");
                return;
            }

            if (playlistListBox.SelectedItem is not string selectedPlaylist)
            {
                MessageBox.Show("Please select a playlist first.");
                return;
            }

            playlists[selectedPlaylist].Add(selectedSong.FilePath);

            playlistSongsListBox.Items.Add(selectedSong);
            UpdatePlaybackOrder();
        }

        private void createPlaylistButton_Click(object sender, EventArgs e)
        {
            // Ask the user for a name and create an empty playlist.
            string playlistName = Microsoft.VisualBasic.Interaction.InputBox(
                "Enter a name for your playlist:",
                "New Playlist",
                "Playlist 1");

            if (string.IsNullOrWhiteSpace(playlistName))
            {
                return;
            }

            playlistName = playlistName.Trim();

            if (playlists.ContainsKey(playlistName))
            {
                MessageBox.Show("A playlist with that name already exists.");
                return;
            }

            playlists.Add(playlistName, new List<string>());
            playlistListBox.Items.Add(playlistName);
        }

        private void playlistListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (playlistListBox.SelectedItem is not string selectedPlaylist)
            {
                return;
            }

            // Show the songs that belong to the selected playlist.
            songListBox.ClearSelected();

            playlistSongsListBox.Items.Clear();

            foreach (string songPath in playlists[selectedPlaylist])
            {
                if (songs.TryGetValue(songPath, out Song? song))
                {
                    playlistSongsListBox.Items.Add(song);
                }
            }
            UpdatePlaybackOrder();
        }



        private void removeFromPlaylistButton_Click(object sender, EventArgs e)
        {
            // Remove the selected song from a playlist.
            if (playlistSongsListBox.SelectedItem is Song selectedSong)
            {
                if (playlistListBox.SelectedItem is not string selectedPlaylist)
                {
                    MessageBox.Show("Please select a playlist first.");
                    return;
                }

                playlists[selectedPlaylist].Remove(selectedSong.FilePath);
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
                    songs.Remove(librarySong.FilePath);

                    foreach (List<string> playlistSongs in playlists.Values)
                    {
                        playlistSongs.RemoveAll(songPath => songPath == librarySong.FilePath);
                    }

                    playlistSongsListBox.Items.Remove(librarySong);
                    UpdatePlaybackOrder();
                }

                return;
            }

            // If no playlist song or library song is selected, remove the selected playlist.
            if (playlistListBox.SelectedItem is string playlistToRemove)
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
                    UpdatePlaybackOrder();
                }

                return;
            }

            MessageBox.Show("Please select a song or playlist to remove.");
        }

        private void playlistSongsListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            songListBox.ClearSelected();
        }

        private void songListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            playlistSongsListBox.ClearSelected();

        }


        private void renamePlaylistButton_Click(object sender, EventArgs e)
        {
            // Rename the selected playlist without losing its songs.
            if (playlistListBox.SelectedItem is not string oldName)
            {
                MessageBox.Show("Please select a playlist to rename.");
                return;
            }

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

            if (playlists.ContainsKey(newName))
            {
                MessageBox.Show("A playlist with that name already exists.");
                return;
            }

            List<string> songs = playlists[oldName];

            playlists.Remove(oldName);
            playlists.Add(newName, songs);

            int selectedIndex = playlistListBox.SelectedIndex;
            playlistListBox.Items[selectedIndex] = newName;
            playlistListBox.SelectedIndex = selectedIndex;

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

            // Switch shuffle mode on or off.
            isShuffleEnabled = !isShuffleEnabled;

            UpdatePlaybackOrder();

           
            shuffleButton.Text = "🔀";

            // Change appearance depending on shuffle state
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
            isManualStop = true;
            // Move to the previous song in the current order.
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
            isManualStop = true;
            // Move to the next song in the current order.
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

            isManualStop = false;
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
                // Ignore events from an old or manually stopped output device.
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
    }
}
