# Videomatic

One person's library of videos and their transcripts, read in Obsidian.

## Language

**Install**:
One running copy of Videomatic, serving one person, with its own library and Vault.
_Avoid_: Account, tenant, user (identity code keeps its standard names, such as `IUserContext`)

**Vault**:
The Obsidian vault an Install writes its notes into.
_Avoid_: Library folder

**Video**:
An online video an Install has been asked to keep, from the moment its address is submitted. Once it is Deleted, nothing of it is kept, so submitting it again imports it as a new Video.
_Avoid_: Entry

**Provider**:
The site a Video comes from; YouTube is the only one so far. A Video is recognised as the same one by its Provider and the Provider's ID for it.
_Avoid_: Source, platform

**Import**:
The work of bringing a submitted Video into the library, done by its Jobs.
_Avoid_: Sync, download

**Job**:
One piece of work on a Video: fetching its details, downloading its audio, transcribing it, or Deleting it.
_Avoid_: Task, step

**Submitted**:
The state of a Video whose Import has not yet fetched its details.
_Avoid_: Importing, processing, pending

**Details**:
What the Provider says about a Video: its title, channel, upload date and duration. The Video keeps them as they were fetched, and writes them into its Video note.

**Details fetched**:
The state of a Video whose details are saved and in its Video note, and whose audio is not yet downloaded.

**Audio downloaded**:
The state of a Video whose audio is downloaded and not yet transcribed.

**Ready**:
The state of a Video whose Transcript is in its Video note, even if no speech was found in it.
_Avoid_: Completed, done

**Failed**:
The state of a Video whose Import stopped on its own because a Job gave up. Only a record of the Video and the reason is kept; submitting it again starts the Import over.
_Avoid_: Parked, given up

**Delete**:
The person's request to remove a Video's Video note, with what they wrote in it, and everything else kept for it. Removing the Video note from the Vault asks the same. While the Import is under way it also stops it, and the button for it reads Abort.
_Avoid_: Remove, forget, cancel

**Deleting**:
The state of a Video whose Delete is still under way. It cannot be submitted again until the Delete has finished.

**Deleted**:
What a Video is once its Delete has finished: gone, record and all. Submitting it again, or a playlist that still holds it, imports it as a new Video.

**Check**:
Looking for Video notes that are gone from the Vault, and Deleting those Videos. The person asks for it, and the Install also does it by itself every so often.
_Avoid_: Sync, resync, scan

**Video note**:
The page in the Vault for one Video, where the person reads its Transcript and writes their own text. It holds the only lasting copy of the Transcript and of what the person wrote; its details are also kept by the Video.

**Transcript**:
The text of what is said in a Video, which the person may highlight.

**Import page**:
The page in the Vault where the person submits a video's address and sees how each Import is going.

**Access token**:
The one secret that lets the command line or an Obsidian device use an Install.
_Avoid_: Password, login
