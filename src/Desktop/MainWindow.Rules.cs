using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ContestLogger.Core;
namespace ContestLogger.Desktop;
public partial class MainWindow
{
    readonly Dictionary<string,ContestRule> previewRules=new(StringComparer.Ordinal);
    ContestRule? PreviewRule=>previewRules.GetValueOrDefault(session);
    void ImportRuleClick(object sender,RoutedEventArgs e)
    {
        if(store is null)return;
        try{
            var dlg=new OpenFileDialog{Filter="zLog CFG (*.cfg)|*.cfg|CTESTWIN MD 通常 (*.md)|*.md|CTESTWIN MD 点数付き (*.md)|*.md",CheckFileExists=true};
            if(dlg.ShowDialog()!=true)return;
            var data=ReadRuleBytes(dlg.FileName);
            ContestRule rule;
            if(dlg.FilterIndex==1){
                var dat=new OpenFileDialog{Filter="zLog DAT (*.dat)|*.dat",CheckFileExists=true,Title="CFG指定のDATを選択（不要なら取消）"};
                bool chosen=dat.ShowDialog()==true;
                rule=ContestRules.ReadCfg(Path.GetFileName(dlg.FileName),data,chosen?ReadRuleBytes(dat.FileName):null,chosen?dat.FileName:null);
            }else rule=ContestRules.ReadMd(Path.GetFileName(dlg.FileName),data,dlg.FilterIndex==3);
            if(!rule.CanPreview){MessageBox.Show(string.Join("\n",rule.Warnings),"未対応規約：採点を開始しません");return;}
            var choice=MessageBox.Show($"{rule.Name}\nマルチ定義 {rule.Multis.Count} 件\nSHA-256: {rule.Hash}\n\n現在のセッションに試算用規約を適用します。\n期間・部門・バンド制約と公式得点は未検証です。\n再起動時は解除されます。","規約の試算",MessageBoxButton.OKCancel);
            if(choice!=MessageBoxResult.OK)return;
            previewRules[session]=rule;Refresh();
        }catch(Exception ex){Error(ex);}
    }
    static byte[] ReadRuleBytes(string path)
    {
        if(new FileInfo(path).Length>4*1024*1024)throw new IOException("定義ファイル上限4MB");
        return File.ReadAllBytes(path);
    }
    void ClearRuleClick(object sender,RoutedEventArgs e){previewRules.Remove(session);Refresh();}
    void ScoreDetailsClick(object sender,RoutedEventArgs e)
    {
        if(PreviewRule is not {} rule){MessageBox.Show("試算用の規約を読み込んでください。");return;}
        try{
            var result=ContestRules.Score(rule,active);
            var panel=new DockPanel{Margin=new Thickness(8)};
            var summary=new TextBlock{Text=$"{rule.Name}　試算 POINT {result.Points} / MULTI {result.Multis} / SCORE {result.Score}\n有効候補 {result.Valid} / DUPE {result.Dupes} / 要確認 {result.Review}\n公式規約との一致は未検証。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)};
            DockPanel.SetDock(summary,Dock.Top);panel.Children.Add(summary);
            panel.Children.Add(new DataGrid{AutoGenerateColumns=true,IsReadOnly=true,CanUserAddRows=false,ItemsSource=result.Lines});
            new Window{Owner=this,Title="得点・マルチ試算明細",Width=900,Height=480,Content=panel,WindowStartupLocation=WindowStartupLocation.CenterOwner}.ShowDialog();
        }catch(Exception ex){Error(ex);}
    }
    void RefreshScore()
    {
        if(PreviewRule is not {} rule){ScoreSummary.Text="POINT / MULTI / SCORE : 未採点";return;}
        try{
            var s=ContestRules.Score(rule,active);
            ScoreSummary.Text=$"試算 POINT {s.Points} / MULTI {s.Multis} / SCORE {s.Score} / 要確認 {s.Review}";
        }catch(Exception ex){ScoreSummary.Text="試算停止: "+ex.Message;}
    }
    bool HasDuplicate(Qso q)=>PreviewRule is {} rule?active.Any(x=>x.Id!=q.Id&&rule.DupeKey(x)==rule.DupeKey(q)):store?.PossibleDuplicate(q)==true;
}
