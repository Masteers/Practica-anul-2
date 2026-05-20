GO
USE XtifyDB;
GO

CREATE TABLE Users (
    UserID INT IDENTITY(1,1) PRIMARY KEY,
    FullName NVARCHAR(100) NOT NULL,
    Username NVARCHAR(50) NOT NULL UNIQUE,
    Email NVARCHAR(100) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(255) NOT NULL,
    AvatarURL NVARCHAR(500) NULL,
    Bio NVARCHAR(500) NULL,
    IsArtist BIT DEFAULT 0,
    IsVerifiedArtist BIT DEFAULT 0,
    ArtistID INT NULL,
    CreatedAt DATETIME DEFAULT GETDATE(),
    IsActive BIT DEFAULT 1
);

CREATE TABLE Genres (
    GenreID INT IDENTITY(1,1) PRIMARY KEY,
    GenreName NVARCHAR(50) NOT NULL UNIQUE
);

CREATE TABLE Artists (
    ArtistID INT IDENTITY(1,1) PRIMARY KEY,
    ArtistName NVARCHAR(100) NOT NULL,
    Bio NVARCHAR(1000) NULL,
    Country NVARCHAR(50) NULL,
    ImageURL NVARCHAR(500) NULL,
    CreatedAt DATETIME DEFAULT GETDATE()
);

ALTER TABLE Users
ADD CONSTRAINT FK_Users_Artists FOREIGN KEY (ArtistID) REFERENCES Artists(ArtistID);

CREATE TABLE Albums (
    AlbumID INT IDENTITY(1,1) PRIMARY KEY,
    AlbumTitle NVARCHAR(200) NOT NULL,
    ArtistID INT NOT NULL,
    GenreID INT NULL,
    ReleaseYear INT NULL,
    CoverImageURL NVARCHAR(500) NULL,
    CreatedAt DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (ArtistID) REFERENCES Artists(ArtistID) ON DELETE CASCADE,
    FOREIGN KEY (GenreID) REFERENCES Genres(GenreID) ON DELETE SET NULL
);

CREATE TABLE Songs (
    SongID INT IDENTITY(1,1) PRIMARY KEY,
    SongTitle NVARCHAR(200) NOT NULL,
    ArtistID INT NOT NULL,
    AlbumID INT NULL,
    GenreID INT NULL,
    Duration INT NOT NULL,
    FilePath NVARCHAR(500) NOT NULL,
    CoverArtURL NVARCHAR(500) NULL,
    PlayCount INT DEFAULT 0,
    UploadedByUserID INT NULL,
    UploadedAt DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (ArtistID) REFERENCES Artists(ArtistID),
    FOREIGN KEY (AlbumID) REFERENCES Albums(AlbumID),
    FOREIGN KEY (GenreID) REFERENCES Genres(GenreID),
    FOREIGN KEY (UploadedByUserID) REFERENCES Users(UserID)
);

CREATE TABLE Playlists (
    PlaylistID INT IDENTITY(1,1) PRIMARY KEY,
    PlaylistName NVARCHAR(100) NOT NULL,
    UserID INT NOT NULL,
    Description NVARCHAR(500) NOT NULL DEFAULT '',
    IsPublic BIT DEFAULT 1,
    CreatedAt DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE
);

CREATE TABLE PlaylistSongs (
    PlaylistID INT NOT NULL,
    SongID INT NOT NULL,
    OrderIndex INT NOT NULL,
    AddedAt DATETIME DEFAULT GETDATE(),
    PRIMARY KEY (PlaylistID, SongID),
    FOREIGN KEY (PlaylistID) REFERENCES Playlists(PlaylistID) ON DELETE CASCADE,
    FOREIGN KEY (SongID) REFERENCES Songs(SongID) ON DELETE CASCADE
);

CREATE TABLE ListeningHistory (
    HistoryID INT IDENTITY(1,1) PRIMARY KEY,
    UserID INT NOT NULL,
    SongID INT NOT NULL,
    ListenedAt DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE,
    FOREIGN KEY (SongID) REFERENCES Songs(SongID) ON DELETE CASCADE
);

CREATE TABLE SongLikes (
    UserID INT NOT NULL,
    SongID INT NOT NULL,
    LikedAt DATETIME DEFAULT GETDATE(),
    PRIMARY KEY (UserID, SongID),
    FOREIGN KEY (UserID) REFERENCES Users(UserID),
    FOREIGN KEY (SongID) REFERENCES Songs(SongID)
);

CREATE TABLE AlbumLikes (
    UserID INT NOT NULL,
    AlbumID INT NOT NULL,
    LikedAt DATETIME DEFAULT GETDATE(),
    PRIMARY KEY (UserID, AlbumID),
    FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE,
    FOREIGN KEY (AlbumID) REFERENCES Albums(AlbumID) ON DELETE CASCADE
);

CREATE TABLE Comments (
    CommentID INT IDENTITY(1,1) PRIMARY KEY,
    UserID INT NOT NULL,
    SongID INT NOT NULL,
    CommentText NVARCHAR(500) NOT NULL,
    CreatedAt DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (UserID) REFERENCES Users(UserID),
    FOREIGN KEY (SongID) REFERENCES Songs(SongID)
);

CREATE TABLE FeedPosts (
    PostID INT IDENTITY(1,1) PRIMARY KEY,
    UserID INT NOT NULL,
    SongID INT NULL,
    PostText NVARCHAR(1000) NOT NULL,
    CreatedAt DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (UserID) REFERENCES Users(UserID) ON DELETE CASCADE,
    FOREIGN KEY (SongID) REFERENCES Songs(SongID) ON DELETE SET NULL
);

CREATE TABLE FollowsArtist (
    UserID INT NOT NULL,
    ArtistID INT NOT NULL,
    FollowedAt DATETIME DEFAULT GETDATE(),
    PRIMARY KEY (UserID, ArtistID),
    FOREIGN KEY (UserID) REFERENCES Users(UserID),
    FOREIGN KEY (ArtistID) REFERENCES Artists(ArtistID)
);

CREATE TABLE UserFollows (
    FollowerID INT NOT NULL,
    FollowedID INT NOT NULL,
    FollowedAt DATETIME DEFAULT GETDATE(),
    PRIMARY KEY (FollowerID, FollowedID),
    FOREIGN KEY (FollowerID) REFERENCES Users(UserID),
    FOREIGN KEY (FollowedID) REFERENCES Users(UserID),
    CHECK (FollowerID <> FollowedID)
);

INSERT INTO Genres (GenreName) VALUES
('Pop'), ('Rock'), ('Hip-Hop'), ('Electronic'), ('Jazz'), ('Classical'), ('R&B'), ('Country');

INSERT INTO Artists (ArtistName, Bio, Country) VALUES
('The Weeknd', 'Canadian singer, songwriter, and record producer.', 'Canada'),
('Dua Lipa', 'English and Albanian singer and songwriter.', 'United Kingdom'),
('Justin Bieber', 'Canadian singer and songwriter.', 'Canada');

INSERT INTO Albums (AlbumTitle, ArtistID, GenreID, ReleaseYear) VALUES
('After Hours', 1, 1, 2020),
('Future Nostalgia', 2, 1, 2020),
('Justice', 3, 1, 2021);

INSERT INTO Songs (SongTitle, ArtistID, AlbumID, GenreID, Duration, FilePath, PlayCount) VALUES
('Blinding Lights', 1, 1, 1, 200, '/music/blinding_lights.mp3', 2100000),
('Save Your Tears', 1, 1, 1, 215, '/music/save_your_tears.mp3', 1500000),
('Levitating', 2, 2, 1, 203, '/music/levitating.mp3', 1800000),
('Peaches', 3, 3, 3, 198, '/music/peaches.mp3', 1200000),
('Guide Of The Summer', 1, NULL, 1, 252, '/music/guide_of_the_summer.mp3', 890000);

INSERT INTO Users (FullName, Username, Email, PasswordHash, Bio, IsArtist, IsVerifiedArtist) VALUES
('John Doe', 'johndoe', 'john@example.com', '5e884898da28047151d0e56f8dc6292773603d0d6aabbdd62a11ef721d1542d8', 'Music fan and playlist curator.', 0, 0),
('Jane Smith', 'janesmith', 'jane@example.com', '5e884898da28047151d0e56f8dc6292773603d0d6aabbdd62a11ef721d1542d8', 'Collecting late-night tracks.', 0, 0);

INSERT INTO Playlists (PlaylistName, UserID, Description, IsPublic) VALUES
('My Favorites', 1, 'Songs John keeps on repeat.', 1),
('Chill Vibes', 1, 'Quiet tracks for evenings.', 0),
('Workout Hits', 2, 'High energy tracks for training.', 1);

INSERT INTO PlaylistSongs (PlaylistID, SongID, OrderIndex) VALUES
(1, 1, 1), (1, 3, 2), (1, 5, 3),
(2, 2, 1), (2, 4, 2),
(3, 1, 1), (3, 3, 2);

INSERT INTO ListeningHistory (UserID, SongID, ListenedAt) VALUES
(1, 1, DATEADD(day, -2, GETDATE())),
(1, 3, DATEADD(day, -1, GETDATE())),
(2, 1, GETDATE()),
(2, 5, GETDATE());

INSERT INTO SongLikes (UserID, SongID) VALUES
(1, 1), (1, 3), (2, 1), (2, 5);

INSERT INTO AlbumLikes (UserID, AlbumID) VALUES
(1, 1), (2, 2);

INSERT INTO Comments (UserID, SongID, CommentText) VALUES
(2, 1, 'This track is fire! Love the beat drop at 1:30'),
(1, 3, 'Dua Lipa never disappoints');

INSERT INTO FeedPosts (UserID, SongID, PostText) VALUES
(2, 1, 'This track is fire! Love the beat drop at 1:30'),
(1, 3, 'Dua Lipa never disappoints'),
(1, NULL, 'Welcome to Xtify. This post lives directly in SQL Server.');

INSERT INTO FollowsArtist (UserID, ArtistID) VALUES
(1, 1), (1, 2), (2, 1);

INSERT INTO UserFollows (FollowerID, FollowedID) VALUES
(1, 2), (2, 1);

CREATE INDEX IX_Songs_ArtistID ON Songs(ArtistID);
CREATE INDEX IX_Songs_GenreID ON Songs(GenreID);
CREATE INDEX IX_ListeningHistory_UserID ON ListeningHistory(UserID);
CREATE INDEX IX_ListeningHistory_ListenedAt ON ListeningHistory(ListenedAt);
CREATE INDEX IX_SongLikes_SongID ON SongLikes(SongID);
CREATE INDEX IX_Comments_SongID ON Comments(SongID);
CREATE INDEX IX_FeedPosts_UserID ON FeedPosts(UserID);
CREATE INDEX IX_FeedPosts_CreatedAt ON FeedPosts(CreatedAt DESC);
CREATE INDEX IX_Playlists_UserID ON Playlists(UserID);
CREATE INDEX IX_FollowsArtist_UserID ON FollowsArtist(UserID);
CREATE INDEX IX_AlbumLikes_AlbumID ON AlbumLikes(AlbumID);

GO

CREATE VIEW vw_SocialFeed AS
SELECT
    fp.PostID,
    u.Username AS UserName,
    fp.SongID,
    COALESCE(s.SongTitle, 'Status update') AS SongTitle,
    COALESCE(a.ArtistName, 'Xtify Feed') AS ArtistName,
    fp.PostText,
    fp.CreatedAt,
    CASE
        WHEN fp.SongID IS NULL THEN 0
        ELSE (SELECT COUNT(*) FROM SongLikes WHERE SongID = fp.SongID)
    END AS LikeCount,
    CASE
        WHEN fp.SongID IS NULL THEN 0
        ELSE (SELECT COUNT(*) FROM Comments WHERE SongID = fp.SongID)
    END AS CommentCount
FROM FeedPosts fp
INNER JOIN Users u ON fp.UserID = u.UserID
LEFT JOIN Songs s ON fp.SongID = s.SongID
LEFT JOIN Artists a ON s.ArtistID = a.ArtistID;
GO
