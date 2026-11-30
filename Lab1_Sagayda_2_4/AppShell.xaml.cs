namespace Lab1_Sagayda_2_4
{
    public partial class AppShell : Shell
    {
        public AppShell(MainPage mainPage, Services.DeepLinkService deepLinkService)
        {
            InitializeComponent();
            MainShellContent.Content = mainPage;
            Routing.RegisterRoute("studentdetail", typeof(Views.StudentDetailPage));
            Routing.RegisterRoute("settings", typeof(Views.SettingsPage));
            Routing.RegisterRoute("logs", typeof(Views.LogsPage));
            Routing.RegisterRoute("incidentnew", typeof(Views.IncidentPage));
            Routing.RegisterRoute("inspectionmap", typeof(Views.InspectionMapPage));
            Routing.RegisterRoute("inspections", typeof(Views.InspectionsPage));
            Routing.RegisterRoute("inspectiondetail", typeof(Views.InspectionDetailPage));
            mainPage.Loaded += (_, _) => deepLinkService.SetShellReady(this);
        }
    }
}
