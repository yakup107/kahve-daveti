USE master;
GO

IF DB_ID(N'CoffeeInvite') IS NULL
    CREATE DATABASE [CoffeeInvite];
GO

USE [CoffeeInvite];
GO

-- USE başarısız olursa tabloları ve yordamları başka bir veritabanında oluşturma.
IF DB_NAME() <> N'CoffeeInvite'
    SET NOEXEC ON;
GO

SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;
GO

IF OBJECT_ID(N'dbo.CoffeeResponse', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CoffeeResponse (
        InviteHash binary(32) NOT NULL CONSTRAINT PK_CoffeeResponse PRIMARY KEY,
        Accepted bit NOT NULL,
        RespondedAt datetimeoffset(0) NOT NULL,
        MeetingAt datetimeoffset(0) NULL,
        MeetingSuggestedAt datetimeoffset(0) NULL,
        CONSTRAINT CK_CoffeeResponse_Meeting CHECK (
            (MeetingAt IS NULL AND MeetingSuggestedAt IS NULL) OR
            (Accepted = 1 AND MeetingAt IS NOT NULL AND MeetingSuggestedAt IS NOT NULL)
        )
    );
END;
GO

IF OBJECT_ID(N'dbo.CoffeeNotice', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CoffeeNotice (
        Id bigint IDENTITY CONSTRAINT PK_CoffeeNotice PRIMARY KEY,
        InviteHash binary(32) NOT NULL REFERENCES dbo.CoffeeResponse(InviteHash),
        Accepted bit NOT NULL,
        RecordedAt datetimeoffset(0) NOT NULL,
        MeetingAt datetimeoffset(0) NULL,
        SentAt datetimeoffset(0) NULL
    );
    CREATE INDEX IX_CoffeeNotice_Pending ON dbo.CoffeeNotice (InviteHash, Id) WHERE SentAt IS NULL;
END;
GO

CREATE OR ALTER PROCEDURE dbo.SaveCoffeeResponse
    @InviteHash binary(32),
    @Accepted bit,
    @MeetingAt datetimeoffset(0) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @PreviousAnswer bit, @PreviousMeeting datetimeoffset(0), @Status int = 0;
    DECLARE @Now datetimeoffset(0) = TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00');

    BEGIN TRANSACTION;
    SELECT @PreviousAnswer = Accepted, @PreviousMeeting = MeetingAt
    FROM dbo.CoffeeResponse WITH (UPDLOCK, HOLDLOCK)
    WHERE InviteHash = @InviteHash;

    IF @MeetingAt IS NULL AND @PreviousAnswer IS NULL
    BEGIN
        INSERT dbo.CoffeeResponse (InviteHash, Accepted, RespondedAt)
        VALUES (@InviteHash, @Accepted, @Now);
        INSERT dbo.CoffeeNotice (InviteHash, Accepted, RecordedAt)
        VALUES (@InviteHash, @Accepted, @Now);
    END
    ELSE IF @PreviousAnswer IS NULL OR @PreviousAnswer <> @Accepted
        SET @Status = 1;
    ELSE IF @MeetingAt IS NOT NULL
    BEGIN
        IF @PreviousMeeting IS NOT NULL AND @PreviousMeeting <> @MeetingAt
            SET @Status = 1;
        ELSE IF @PreviousMeeting IS NULL
        BEGIN
            IF @MeetingAt <= @Now OR @MeetingAt > DATEADD(year, 1, @Now)
                SET @Status = 2;
            ELSE
            BEGIN
                UPDATE dbo.CoffeeResponse
                SET MeetingAt = @MeetingAt, MeetingSuggestedAt = @Now
                WHERE InviteHash = @InviteHash;
                INSERT dbo.CoffeeNotice (InviteHash, Accepted, RecordedAt, MeetingAt)
                VALUES (@InviteHash, @Accepted, @Now, @MeetingAt);
                SET @PreviousMeeting = @MeetingAt;
            END;
        END;
    END;
    COMMIT TRANSACTION;

    SELECT @Status AS Status, @PreviousMeeting AS MeetingAt;
END;
GO

CREATE OR ALTER PROCEDURE dbo.NextCoffeeNotice @InviteHash binary(32)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT TOP (1) Id, Accepted, RecordedAt, MeetingAt
    FROM dbo.CoffeeNotice
    WHERE InviteHash = @InviteHash AND SentAt IS NULL
    ORDER BY Id;
END;
GO

CREATE OR ALTER PROCEDURE dbo.CompleteCoffeeNotice @Id bigint, @InviteHash binary(32)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.CoffeeNotice
    SET SentAt = TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')
    WHERE Id = @Id AND InviteHash = @InviteHash AND SentAt IS NULL;
END;
GO

SET NOEXEC OFF;
GO
