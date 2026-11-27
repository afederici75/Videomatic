# Videomatic

One person's library of videos and their transcripts, read in Obsidian.

## Language

**Install**:
One running copy of Videomatic, serving one person, with its own library and Vault.
_Avoid_: Account, tenant, user (identity code keeps its standard names, such as `IUserContext`)

**Vault**:
The Obsidian vault an Install writes its notes into.
_Avoid_: Library folder

**Vault folder**:
The one folder in the Vault that an Install writes into. Removing it asks for the Videos whose notes went with it, and the Failed ones, to be imported again.

**Video**:
An online video an Install has been asked to keep, from the moment its address is submitted. Once it is Deleted, only that fact is remembered.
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

**Importing**:
The state of a Video whose Import is still under way.
_Avoid_: Processing, pending

**Ready**:
The state of a Video whose Transcript is in its Video note, even if no speech was found in it.
_Avoid_: Completed, done

**Failed**:
The state of a Video whose Import stopped on its own because a Job gave up. Only a record of the Video and the reason is kept; submitting it again starts the Import over.
_Avoid_: Parked, given up

**Delete**:
The person's request to remove a Video's Video note, with what they wrote in it, and everything else kept for it. Removing the Video note from the Vault asks the same, unless the whole Vault folder went with it. While the Video is Importing it also stops the Import, and the button for it reads Abort.
_Avoid_: Remove, forget, cancel

**Deleting**:
The state of a Video whose Delete is still under way. It cannot be submitted again until the Delete has finished.

**Deleted**:
The state of a Video whose Delete has finished. Nothing brings it back unless the person submits it again.

**Check**:
Looking for Video notes that are gone from the Vault, and Deleting those Videos, unless the whole Vault folder went with them. The person asks for it, and the Install also does it by itself every so often.
_Avoid_: Sync, resync, scan

**Video note**:
The page in the Vault for one Video, where the person reads its Transcript and writes their own text. It holds the only lasting copy of the Video's details and Transcript.

**Transcript**:
The text of what is said in a Video, which the person may highlight.

**Import page**:
The page in the Vault where the person submits a video's address and sees how each Import is going.

**Access token**:
The one secret that lets the command line or an Obsidian device use an Install.
_Avoid_: Password, login
