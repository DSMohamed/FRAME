// SPDX-License-Identifier: MPL-2.0
using static Frame.Format;
namespace Frame;

public partial class MainWindow
{
    static string Backup=>Path.Combine(Storage.Root,"Recovery.previous.frame");
    string recoverySource="none",recoveryError="";
    bool recoveryBlocked,restoring;
    object RecoveryInfo()=>new{source=recoverySource,error=recoveryError,
        current=File.Exists(Storage.Recovery),previous=File.Exists(Backup),blocked=recoveryBlocked};

    void ClearRecovery()
    {
        if(recoveryBlocked)return;
        File.Delete(Backup);
        File.Delete(Storage.Recovery);
    }
    void SaveRecovery()
    {
        try{
            Require(!recoveryBlocked,"Recovery files could not be preserved. Save a copy and restart.");
            if(restoring&&recoverySource=="current")return;
            if(edit.Dirty)Atomic(Storage.Recovery,Doc.Serialize(),backup:Backup);
            else ClearRecovery();
            recoveryError="";
        }catch(Exception ex){
            recoveryError=ex.Message;
            Status("Autosave unavailable: "+ex.Message,true);
        }
    }
    bool RestoreRecovery()
    {
        foreach(string path in new[]{Storage.Recovery,Backup}){
            if(!File.Exists(path))continue;
            Project snapshot;
            try{snapshot=Project.Load(path);}
            catch(Exception ex){
                // Never overwrite an unreadable project if it could not be quarantined.
                try{File.Move(path,Path.Combine(Storage.Projects,"Recovery-"+Id()+".frame"));}
                catch{recoveryBlocked=true;}
                recoveryError=ex.Message;
                continue;
            }
            recoverySource=path==Backup?"previous":"current";
            restoring=true;
            try{edit.Open(snapshot,null,true);}
            finally{restoring=false;}
            if(recoveryError=="")Status(recoverySource=="previous"?
                "Recovered the previous autosave. Save a copy and check the last edit.":
                "Recovered unsaved edits. Use Save as to keep this project.");
            return true;
        }
        if(recoveryError!=""){
            string error=recoveryError;
            edit.Open(new Project());
            recoveryError=error;
            Status("Could not read autosave. Check Studio and Projects. "+error,true);
            return true;
        }
        return false;
    }
}
