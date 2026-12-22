using System;
using System.Drawing;
using System.Windows.Forms;

partial class Orbit {
    const string DeckNextPageAction="Next Deck page",DeckPreviousPageAction="Previous Deck page",DeckGoToPageAction="Go to Deck page";
    const string NavigationGroup="Deck navigation";
    static readonly string[] DeckNavigationKinds={DeckNextPageAction,DeckPreviousPageAction,DeckGoToPageAction};
    static bool IsDeckPageNavigation(string kind){
        return kind==DeckNextPageAction||kind==DeckPreviousPageAction||kind==DeckGoToPageAction;
    }
    static bool ValidDeckPageTarget(string target){
        Guid id;
        return Guid.TryParseExact(target,"N",out id)&&id!=Guid.Empty;
    }
    int DeckNavigationTarget(string target){
        Guid id;
        if(!Guid.TryParseExact(target,"N",out id)||id==Guid.Empty)return -1;
        return Array.IndexOf(pageIds,id);
    }
    static DeckChoice[] DeckPageNavigationChoices(){
        return new[]{
            new DeckChoice("deck-next-page",DeckNextPageAction,"Next Deck page",NavigationGroup,DeckInput.None,"Switch to the next Deck page, wrapping at the end."),
            new DeckChoice("deck-previous-page",DeckPreviousPageAction,"Previous Deck page",NavigationGroup,DeckInput.None,"Switch to the previous Deck page, wrapping at the beginning."),
            new DeckChoice("deck-go-page",DeckGoToPageAction,"Go to Deck page",NavigationGroup,DeckInput.Page,"Choose a named Deck page. The link follows that page when renamed or moved.")
        };
    }
    bool TryExecuteDeckNavigation(Tile tile){
        if(!IsDeckPageNavigation(tile.kind))return false;
        // Navigation is an internal UI action only, never sent to a game or
        // run when editing, previewing or importing a configuration.
        if(!deck||editing||orbitModalDepth!=0||closing)return true;
        int target=tile.kind==DeckNextPageAction?StepOrbitDeckPage(bank,1,profiles.Length):
            tile.kind==DeckPreviousPageAction?StepOrbitDeckPage(bank,-1,profiles.Length):DeckNavigationTarget(tile.target);
        if(target<0||target>=profiles.Length){Notify("Page unavailable — Edit to relink");return true;}
        ShowDeckPage(target);
        return true;
    }
    string DeckNavigationLabel(Tile tile){
        if(tile.kind==DeckNextPageAction)return "Next Deck page";
        if(tile.kind==DeckPreviousPageAction)return "Previous Deck page";
        int index=DeckNavigationTarget(tile.target);
        return index>=0&&index<profiles.Length?"Go to "+profiles[index]:"Page unavailable — Edit to relink";
    }
    void DrawDeckNavigationArt(Tile tile,Rectangle art,Image image){
        int dest=tile.kind==DeckGoToPageAction?DeckNavigationTarget(tile.target):-1;
        if(tile.kind==DeckGoToPageAction&&(dest<0||dest>=profiles.Length)){
            Center("PAGE UNAVAILABLE",art,Math.Max(10,Math.Min(16,art.Height/3)),gold);
        }else if(image!=null){
            var fit=ContainImage(art,image.Size);
            if(!fit.IsEmpty)g.DrawImage(image,fit);
        }else if(tile.kind==DeckGoToPageAction){
            Center(profiles[dest],art,Math.Max(10,Math.Min(25,Math.Min(art.Height/3,art.Width/4))),gold);
        }else{
            Center(tile.kind==DeckNextPageAction?"→":"←",art,Math.Max(12,Math.Min(64,Math.Min(art.Width,art.Height)*3/4)),gold);
        }
    }
}
