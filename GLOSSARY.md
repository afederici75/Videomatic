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
An online video an Install has been asked to keep, from the moment its address is submitted until it is Deleted.
_Avoid_: Entry

**Provider**:
The site a Video comes from; YouTube is the only one so far. A Video is recognised as the same one by its Provider and the Provider's ID for it.
_Avoid_: Source, platform

**Import**:
The work of bringing a submitted Video into the library, done by its Jobs.
_Avoid_: Sync, download

**Job**:
One piece of work on a Video: fetching its details, downloading its audio, or transcribing it.
_Avoid_: Task, step

**Importing**:
The state of a Video whose Import is still under way.
_Avoid_: Processing, pending

**Ready**:
The state of a Video whose Transcript is in its Video note, even if no speech was found in it.
_Avoid_: Completed, done

**Failed**:
The state of a Video whose Import stopped because a Job gave up. It stays so until the person retries it.
_Avoid_: Parked, given up

**Retry**:
The person's request to restart the Job that made a Video Failed, keeping the Jobs already done. If the Video note is gone, the whole Import starts over with a new one.
_Avoid_: Refresh, re-import

**Delete**:
The person's request to remove a Video and its Video note, along with what they wrote in it.
_Avoid_: Remove, forget

**Video note**:
The page in the Vault for one Video, where the person reads its Transcript and writes their own text. It holds the only lasting copy of the Video's details and Transcript.

**Transcript**:
The text of what is said in a Video, which the person may highlight.

**Import page**:
The page in the Vault where the person submits a video's address and sees how each Import is going.

**Access token**:
The one secret that lets the command line or an Obsidian device use an Install.
_Avoid_: Password, login
