using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ContestLogger.Core;
using Microsoft.Win32;
namespace ContestLogger.Desktop;
public partial class MainWindow:Window
{
    LogStore? store;
    List<Qso> active=[];
    string session="Practice";
    Qso? editing;
    bool showDeleted,loading;
    (string Own,string Op,string TxNr,string Band,string Mode)? previousContext;
    public MainWindow(){InitializeComponent();}
    void Start(object s,RoutedEventArgs e)
    {
        try{store=new LogStore(Path.Combine(AppContext.BaseDirectory,"data","pilot.sqlite"));
            Band.ItemsSource=LogStore.Bands;Mode.ItemsSource=LogStore.Modes;Band.SelectedItem="7";Mode.SelectedItem="CW";Clear();Refresh();}
        catch(Exception ex){Error(ex);Close();}
    }
    string Value(ComboBox box)=>box.SelectedItem as string??"";
    Qso Draft()=>new(editing?.Id??Guid.NewGuid().ToString("D"),session,editing?.Utc??LogStore.Now(),Call.Text,Value(Band),Value(Mode),RxRst.Text,RxNr.Text,TxRst.Text,TxNr.Text,OwnCall.Text,Operator.Text,Note.Text);
    void Refresh()
    {
        if(store is null)return;
        active=store.List(session);Rows.ItemsSource=showDeleted?store.List(session,true):active;
        Count.Text=$"QSO: {active.Count} 件";RefreshScore();Status.Text=$"{session} / {(showDeleted?"削除済み表示":"通常表示")}";ShowHint();
    }
    void Clear()
    {
        loading=true;editing=null;
        if(previousContext is { } p){OwnCall.Text=p.Own;Operator.Text=p.Op;TxNr.Text=p.TxNr;Band.SelectedItem=p.Band;Mode.SelectedItem=p.Mode;previousContext=null;}
        Call.Clear();RxNr.Clear();Note.Clear();
        RxRst.Text=Value(Mode) is "CW" or "RTTY"?"599":"59";TxRst.Text=RxRst.Text;
        EntryTitle.Text="交信入力（Enterで登録 / Escで取消）";loading=false;ShowHint();Call.Focus();
    }
    void ShowHint()
    {
        if(loading||Hint is null||Call is null||Band is null||Mode is null)return;
        var text=Call.Text.Trim().ToUpperInvariant();if(text.Length==0){Hint.Text="";return;}
        var dupe=PreviewRule is {} rule?active.Any(q=>q.Id!=editing?.Id&&rule.DupeKey(q)==rule.DupeKey(Draft() with {Call=text})):active.Any(q=>q.Id!=editing?.Id&&q.Call==text&&q.Band==Value(Band)&&q.Mode==Value(Mode));
        var partial=string.Join("  ",active.Select(q=>q.Call).Distinct().Where(c=>c.StartsWith(text,StringComparison.Ordinal)).Take(8));
        Hint.Text=(dupe?"重複候補（登録可能）  ":"")+(partial.Length>0?"候補: "+partial:"");
    }
    void HintChanged(object s,TextChangedEventArgs e)=>ShowHint();
    void ChoiceChanged(object s,SelectionChangedEventArgs e)
    {
        if(!loading&&editing is null&&RxRst is not null&&TxRst is not null&&s==Mode)
            RxRst.Text=TxRst.Text=Value(Mode) is "CW" or "RTTY"?"599":"59";
        ShowHint();
    }
    void Save()
    {
        if(store is null)return;
        try{
            var draft=LogStore.Normalize(Draft());
            if(HasDuplicate(draft)&&MessageBox.Show("重複候補です。交信を記録しますか？","重複候補",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            store.Save(draft,editing);
            showDeleted=false;Clear();
            try{Refresh();Status.Text+=" / 保存完了";}catch(Exception ex){MessageBox.Show("保存済みですが一覧更新に失敗しました: "+ex.Message);}
        }catch(Exception ex){Error(ex);}
    }
    void Error(Exception ex){Status.Text="処理失敗: "+ex.Message;MessageBox.Show(ex.Message,"処理エラー",MessageBoxButton.OK,MessageBoxImage.Error);}
    bool Discard()=> (editing is null&&string.IsNullOrWhiteSpace(Call.Text)&&string.IsNullOrWhiteSpace(RxNr.Text)&&string.IsNullOrWhiteSpace(Note.Text))||MessageBox.Show("入力中の交信を破棄しますか？","確認",MessageBoxButton.YesNo)==MessageBoxResult.Yes;
    void Edit()
    {
        if(store is null||Rows.SelectedItem is not Qso q||!Discard())return;
        try{
            if(q.Deleted){if(MessageBox.Show("選択した交信を復元しますか？","復元",MessageBoxButton.YesNo)==MessageBoxResult.Yes){store.SetDeleted(q,false);Clear();Refresh();}return;}
            if(previousContext is null)previousContext=(OwnCall.Text,Operator.Text,TxNr.Text,Value(Band),Value(Mode));
            loading=true;editing=q;Call.Text=q.Call;Band.SelectedItem=q.Band;Mode.SelectedItem=q.Mode;
            RxRst.Text=q.RxRst;RxNr.Text=q.RxNr;TxRst.Text=q.TxRst;TxNr.Text=q.TxNr;OwnCall.Text=q.OwnCall;Operator.Text=q.Operator;Note.Text=q.Note;
            EntryTitle.Text=$"訂正中：{q.LocalTime} / {q.Call}";loading=false;ShowHint();Call.Focus();
        }catch(Exception ex){loading=false;Error(ex);}
    }
    void EditClick(object s,RoutedEventArgs e)=>Edit();
    void EditDoubleClick(object s,MouseButtonEventArgs e)=>Edit();
    void SaveClick(object s,RoutedEventArgs e)=>Save();
    void CancelClick(object s,RoutedEventArgs e){if(Discard())Clear();}
    void DeleteClick(object s,RoutedEventArgs e)
    {
        if(store is null||Rows.SelectedItem is not Qso q||q.Deleted||!Discard())return;
        try{if(MessageBox.Show($"{q.Call} を削除しますか？（復元可能）","削除",MessageBoxButton.YesNo)==MessageBoxResult.Yes){store.SetDeleted(q,true);Clear();Refresh();}}catch(Exception ex){Error(ex);}
    }
    void ToggleDeleted(object s,RoutedEventArgs e){if(!Discard())return;try{Clear();showDeleted=!showDeleted;Refresh();}catch(Exception ex){Error(ex);}}
    void SessionClick(object s,RoutedEventArgs e)
    {
        if(!Discard())return;var value=SessionInput.Text.Trim();if(value.Length is <1 or >100){MessageBox.Show("セッション名を1～100文字で指定してください。");return;}
        try{Clear();session=value;showDeleted=false;Refresh();}catch(Exception ex){Error(ex);}
    }
    void RefreshClick(object s,RoutedEventArgs e){try{Refresh();}catch(Exception ex){Error(ex);}}
    void BackupClick(object s,RoutedEventArgs e)
    {
        if(store is null)return;var dlg=new SaveFileDialog{Filter="SQLite backup (*.sqlite)|*.sqlite",FileName=$"backup-{DateTime.Now:yyyyMMdd-HHmmss}.sqlite",OverwritePrompt=true};
        if(dlg.ShowDialog()==true)try{store.Backup(dlg.FileName);Status.Text="バックアップ完了";}catch(Exception ex){Error(ex);}
    }
    void AboutClick(object s,RoutedEventArgs e)=>MessageBox.Show("Pilot 0.2：ローカル記録・規約読込・得点試算。正式規約との一致、クラウド・送信制御は未検証または未実装。実運用前に検証してください。");
    void ExitClick(object s,RoutedEventArgs e)=>Close();
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e){if(store is not null&&!Discard())e.Cancel=true;base.OnClosing(e);}
    void Keys(object s,KeyEventArgs e)
    {
        if(e.Key==Key.Escape&&Entry.IsKeyboardFocusWithin){e.Handled=true;if(Discard())Clear();}
        else if(e.Key==Key.Enter&&Entry.IsKeyboardFocusWithin&&Keyboard.FocusedElement is TextBox){e.Handled=true;Save();}
    }
}
