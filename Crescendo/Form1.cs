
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

        private readonly PlaylistManager _playlistManager = new PlaylistManager();

        private bool isManualStop = false;
        private bool arePlaylistSongsHidden = false;

        private void UpdatePlaybackOrder()
        {
            _playlistManager.UpdatePlaybackOrder();
        }

        private void PlaySongFromOrder()
        {
            if (_playlistManager.PlaybackOrder.Count == 0)
            {
                return;
            }

            int index = _playlistManager.CurrentSongIndex;

            if (index < 0 || index >= _playlistManager.PlaybackOrder.Count)
            {
                _playlistManager.SetCurrentSongIndex(0);
                index = 0;
            }

            Song selectedSong = _playlistManager.PlaybackOrder[index];

            if (_playlistManager.CurrentPlaylist != null)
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

                if (_playlistManager.AddSong(song))
                {
                    songListBox.Items.Add(song);
                    UpdatePlaybackOrder();
                }
                else
                {
                    MessageBox.Show(
                        "This song is already in your music library.",
                        "Duplicate Song",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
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
            else if (playlistListBox.SelectedItem is Playlist)
            {
                UpdatePlaybackOrder();

                if (_playlistManager.PlaybackOrder.Count > 0)
                {
                    _playlistManager.SetCurrentSongIndex(0);
                    selectedSong = _playlistManager.PlaybackOrder[0];
                    playlistSongsListBox.SelectedItem = selectedSong;
                }
            }

            if (selectedSong == null)
            {
                MessageBox.Show("Please select a song to play.");
                return;
            }

            int selectedIndex = _playlistManager.PlaybackOrder.FindIndex(
                song => song.FilePath == selectedSong.FilePath);

            if (selectedIndex == -1)
            {
                UpdatePlaybackOrder();

                selectedIndex = _playlistManager.PlaybackOrder.FindIndex(
                    song => song.FilePath == selectedSong.FilePath);
            }

            if (selectedIndex == -1)
            {
                return;
            }

            _playlistManager.SetCurrentSongIndex(selectedIndex);

            if (_playlistManager.CurrentSong?.FilePath != selectedSong.FilePath)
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

                _playlistManager.SetCurrentSong(selectedSong);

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
            StopPlayback();
        }

        private void StopPlayback()
        {
            isManualStop = true;

            playbackTimer.Stop();

            outputDevice?.Stop();
            outputDevice?.Dispose();
            outputDevice = null;

            audioFile?.Dispose();
            audioFile = null;

            _playlistManager.SetCurrentSong(null);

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

            if (!_playlistManager.AddSongToPlaylist(selectedPlaylist, selectedSong))
            {
                MessageBox.Show("This song is already in the selected playlist.");
                return;
            }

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
                MessageBox.Show(
                    "Please enter a playlist name.",
                    "Invalid Playlist Name",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                return;
            }

            playlistName = playlistName.Trim();

            Playlist? newPlaylist = _playlistManager.CreatePlaylist(playlistName);

            if (newPlaylist == null)
            {
                MessageBox.Show("A playlist with that name already exists.");
                return;
            }

            playlistListBox.Items.Add(newPlaylist);
        }

        private void playlistListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            arePlaylistSongsHidden = false;
            playlistSongsListBox.Items.Clear();

            if (playlistListBox.SelectedItem is not Playlist selectedPlaylist)
            {
                _playlistManager.SetCurrentPlaylist(null);
                UpdatePlaybackOrder();
                return;
            }

            songListBox.ClearSelected();

            _playlistManager.SetCurrentPlaylist(selectedPlaylist);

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

                _playlistManager.RemoveSongFromPlaylist(selectedPlaylist, selectedSong);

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
                    if (_playlistManager.CurrentSong?.FilePath == librarySong.FilePath)
                    {
                        StopPlayback();
                    }

                    songListBox.Items.Remove(librarySong);

                    _playlistManager.RemoveSongFromLibrary(librarySong);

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
                    _playlistManager.RemovePlaylist(playlistToRemove);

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

                if (playlistListBox.SelectedItem is Playlist selectedPlaylist)
                {
                    _playlistManager.SetCurrentPlaylist(selectedPlaylist);
                }

                UpdatePlaybackOrder();
            }
        }

        private void songListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (songListBox.SelectedItem is Song)
            {
                playlistSongsListBox.ClearSelected();

                if (_playlistManager.CurrentPlaylist != null)
                {
                    _playlistManager.SetCurrentPlaylist(null);
                }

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

            if (!_playlistManager.RenamePlaylist(selectedPlaylist, newName))
            {
                MessageBox.Show("A playlist with that name already exists.");
                return;
            }

            int selectedIndex = playlistListBox.SelectedIndex;

            playlistListBox.BeginUpdate();

            playlistListBox.Items.RemoveAt(selectedIndex);
            playlistListBox.Items.Insert(selectedIndex, selectedPlaylist);

            playlistListBox.SelectedIndex = selectedIndex;

            playlistListBox.EndUpdate();

            UpdatePlaybackOrder();
        }

        private void shuffleButton_Click(object sender, EventArgs e)
        {
            if (_playlistManager.PlaybackOrder.Count == 0)
            {
                UpdatePlaybackOrder();
            }

            if (_playlistManager.PlaybackOrder.Count == 0)
            {
                MessageBox.Show("Please load some songs first.");
                return;
            }

            _playlistManager.ToggleShuffle();

            shuffleButton.Text = "🔀";
            shuffleButton.UseVisualStyleBackColor = false;

            if (_playlistManager.IsShuffleEnabled)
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
            if (songListBox.SelectedItem is Song)
            {
                _playlistManager.SetCurrentPlaylist(null);
            }
            else if (playlistListBox.SelectedItem is Playlist selectedPlaylist)
            {
                _playlistManager.SetCurrentPlaylist(selectedPlaylist);
            }

            if (_playlistManager.PlaybackOrder.Count == 0)
            {
                return;
            }

            _playlistManager.MoveToPreviousSong();

            PlaySongFromOrder();
        }
        private void nextButton_Click(object sender, EventArgs e)
        {
            if (songListBox.SelectedItem is Song)
            {
                _playlistManager.SetCurrentPlaylist(null);
            }
            else if (playlistListBox.SelectedItem is Playlist selectedPlaylist)
            {
                _playlistManager.SetCurrentPlaylist(selectedPlaylist);
            }

            if (_playlistManager.PlaybackOrder.Count == 0)
            {
                return;
            }

            _playlistManager.MoveToNextSong();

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

                if (_playlistManager.PlaybackOrder.Count == 0)
                {
                    return;
                }

                _playlistManager.MoveToNextSong();

                PlaySongFromOrder();
            }));
        }

        private void playlistListBox_MouseDown(object? sender, MouseEventArgs e)
        {
            int clickedIndex = playlistListBox.IndexFromPoint(e.Location);

            if (clickedIndex != ListBox.NoMatches &&
                clickedIndex == playlistListBox.SelectedIndex)
            {
                arePlaylistSongsHidden = !arePlaylistSongsHidden;

                if (arePlaylistSongsHidden)
                {
                    playlistSongsListBox.Items.Clear();
                }
                else if (playlistListBox.SelectedItem is Playlist selectedPlaylist)
                {
                    foreach (Song song in selectedPlaylist.Songs)
                    {
                        playlistSongsListBox.Items.Add(song);
                    }
                }
            }
        }
    }
}
