# Details live on the Video

A Video keeps its title, channel, upload date and duration in the database, as the Provider gave them when its details were fetched, and the details Job saves them in the same save that moves the Video to Details fetched. We first kept them only in the Video note ([0002](0002-the-note-is-the-only-lasting-copy.md)), but lists, searches and filters must answer from the database, and reading every note to do it is slow, fails with the Vault out of reach, and shows nothing for a note that was moved. Keeping them also means a damaged or lost note's properties can be written again.

The two copies cannot drift, because only one is ever written by the app: the details are never read back from the note into the Video, and the person's edits to the properties do not change them. A title the person edits in the note shows in Obsidian, and the Video keeps the one fetched.

The Transcript still lives only in the note, and so does what the person wrote. A rebuilt note starts without either, and the audio is deleted once the Video is Ready, so a lost Transcript cannot be made again. We decide again whether to keep the Transcript in the database when transcription is built.

Videos that were Imported before this change have no details saved, and none is filled in: they show their Provider's ID until they are submitted again.
