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
        private Dictionary<string, string> songPaths = new Dictionary<string, string>();
        private List<Song> songs = new List<Song>();
        // Stores each playlist and the songs inside it.
        private Dictionary<string, List<string>> playlists = new Dictionary<string, List<string>>();
        private string? currentSongName;
        private List<string> playbackOrder = new List<string>();
        private int currentSongIndex = -1;
        private bool isShuffleEnabled = false;
        private string? playbackSourceKey;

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
            List<string> songs = new List<string>();

            // Get songs from the selected playlist, if there is one.
            if (playlistListBox.SelectedItem is string selectedPlaylist)
            {
                songs.AddRange(playlists[selectedPlaylist]);
            }
            else
            {
                // Otherwise, use all songs in the music library.
                foreach (string song in songListBox.Items)
                {
                    songs.Add(song);
                }
            }

            return songs;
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

            string selectedSong = playbackOrder[currentSongIndex];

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

                // Store the song information and its file path.
                Song song = new Song(selectedFilePath, songName, title, artist, album);
                songs.Add(song);

                songPaths[songName] = selectedFilePath;
                songListBox.Items.Add(songName);
            }
        }

        private void playButton_Click(object sender, EventArgs e)
        {
            PlaySong();
        }

        private void PlaySong()
        {
            string? selectedSongName = null;

            // Check whether the song was selected from a playlist or the library.
            if (playlistSongsListBox.SelectedItem is string playlistSong)
            {
                selectedSongName = playlistSong;
            }
            else if (songListBox.SelectedItem is string librarySong)
            {
                selectedSongName = librarySong;
            }

            if (selectedSongName == null)
            {
                MessageBox.Show("Please select a song to play.");
                return;
            }

            string sourceKey = GetPlaybackSourceKey();

            if (playbackSourceKey != sourceKey || playbackOrder.Count == 0)
            {
                UpdatePlaybackOrder();
            }

            int selectedIndex = playbackOrder.IndexOf(selectedSongName);

            if (selectedIndex == -1)
            {
                UpdatePlaybackOrder();
                selectedIndex = playbackOrder.IndexOf(selectedSongName);
            }

            currentSongIndex = selectedIndex;

            if (outputDevice == null)
            {
                outputDevice = new WaveOut();
            }

            if (currentSongName != selectedSongName)
            {
                if (!songPaths.TryGetValue(selectedSongName, out string? selectedFilePath))
                {
                    MessageBox.Show("Could not find the file for this song.");
                    return;
                }

                // Stop the old song before loading the new one.
                outputDevice.Stop();

                audioFile?.Dispose();

                audioFile = new AudioFileReader(selectedFilePath);
                outputDevice.Init(audioFile);

                currentSongName = selectedSongName;

                currentSongLabel.Text = "Now Playing: " + selectedSongName;

                // Display the artist and album information stored for this song.
                Song? selectedSong = songs.Find(song => song.DisplayName == selectedSongName);

                artistLabel.Text = "Artist: " + (selectedSong?.Artist ?? "Unknown");
                albumLabel.Text = "Album: " + (selectedSong?.Album ?? "Unknown");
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
            // Stop the song and return it to the beginning.
            if (outputDevice != null && audioFile != null)
            {
                outputDevice.Stop();
                playbackTimer.Stop();
                audioFile.Position = 0;
                currentTimeLabel.Text = "00:00";
                progressFillPanel.Width = 1;
            }
        }

        private void addToPlaylistButton_Click(object sender, EventArgs e)
        {
            // Add the selected library song to the selected playlist.
            if (songListBox.SelectedItem is not string selectedSong)
            {
                MessageBox.Show("Please select a song first.");
                return;
            }

            if (playlistListBox.SelectedItem is not string selectedPlaylist)
            {
                MessageBox.Show("Please select a playlist first.");
                return;
            }

            playlists[selectedPlaylist].Add(selectedSong);

            playlistSongsListBox.Items.Add(selectedSong);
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

            foreach (string song in playlists[selectedPlaylist])
            {
                playlistSongsListBox.Items.Add(song);
            }
        }



        private void removeFromPlaylistButton_Click(object sender, EventArgs e)
        {
            // Remove the selected song from a playlist.
            if (playlistSongsListBox.SelectedItem is string selectedSong)
            {
                if (playlistListBox.SelectedItem is not string selectedPlaylist)
                {
                    MessageBox.Show("Please select a playlist first.");
                    return;
                }

                playlists[selectedPlaylist].Remove(selectedSong);
                playlistSongsListBox.Items.Remove(selectedSong);

                return;
            }

            if (songListBox.SelectedItem is string librarySong)
            {
                DialogResult result = MessageBox.Show(
                    "Remove this song from the library and all playlists? The audio file on your computer will not be deleted.",
                    "Remove Song",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (result == DialogResult.Yes)
                {
                    songListBox.Items.Remove(librarySong);
                    songPaths.Remove(librarySong);

                    foreach (List<string> songs in playlists.Values)
                    {
                        songs.RemoveAll(song => song == librarySong);
                    }

                    playlistSongsListBox.Items.Remove(librarySong);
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

            PlaySongFromOrder();
        }
    }
}
