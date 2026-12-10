using System.Text;
using GestionCompte.Core;
using GestionCompte.Core.Import;
using GestionCompte.Core.Modeles;

namespace GestionCompte.Tests;

public class ImportReleveTests
{
    /// <summary>Relevé OFX 1 (SGML) au format de la banque de l'utilisateur, avec des valeurs inventées.</summary>
    internal static string Ofx(params string[] operations) => $"""
        Content-Type: application/x-ofx
        OFXHEADER:100
        DATA:OFXSGML
        VERSION:102
        SECURITY:NONE
        ENCODING:USASCII
        CHARSET:1252
        COMPRESSION:NONE
        OLDFILEUID:NONE
        NEWFILEUID:NONE
        <OFX>
        <SIGNONMSGSRSV1>
        <SONRS>
        <STATUS>
        <CODE>0
        <SEVERITY>INFO
        </STATUS>
        <DTSERVER>20261028192928
        <LANGUAGE>FRA
        </SONRS>
        </SIGNONMSGSRSV1>
        <BANKMSGSRSV1>
        <STMTTRNRS>
        <TRNUID>00
        <STMTRS>
        <CURDEF>EUR
        <BANKACCTFROM>
        <BANKID>11111
        <BRANCHID>22222
        <ACCTID>33333A
        <ACCTTYPE>CHECKING
        </BANKACCTFROM>
        <BANKTRANLIST>
        <DTSTART>20261001120000
        <DTEND>20261027120000
        {string.Join("\n", operations)}
        </BANKTRANLIST>
        <LEDGERBAL>
        <BALAMT>-483.45
        <DTASOF>20261027000000
        </LEDGERBAL>
        <AVAILBAL>
        <BALAMT>-483.45
        <DTASOF>20261027000000
        </AVAILBAL>
        </STMTRS>
        </STMTTRNRS>
        </BANKMSGSRSV1>
        </OFX>
        """;

    internal static string Ligne(string type, string date, string montant, string id, string libelle) => $"""
        <STMTTRN>
        <TRNTYPE>{type}
        <DTPOSTED>{date}
        <TRNAMT>{montant}
        <FITID>{id}
        <NAME>{libelle}
        </STMTTRN>
        """;

    // ---- Lecture OFX ----

    [Fact]
    public void Lire_OfxSgml_OperationsEtSolde()
    {
        var releve = ReleveOfx.LireTexte(Ofx(
            Ligne("DEBIT", "20261001", "-41.42", "A1", "CB  COFIDIS AMAZON   30/09/26"),
            Ligne("CREDIT", "20261001", "+12.50", "A2", "VIREMENT CPMS"),
            Ligne("XFER", "20261007", "-17.99", "A3", "PRLV SEPA FREE MOBILE")));

        Assert.Equal(3, releve.Operations.Count);
        var cb = releve.Operations[0];
        Assert.Equal("A1", cb.Identifiant);
        Assert.Equal(new DateOnly(2026, 10, 1), cb.Date);
        Assert.Equal(-41.42m, cb.Montant);
        Assert.Equal("CB COFIDIS AMAZON", cb.Libelle);
        Assert.Equal(12.50m, releve.Operations[1].Montant);
        Assert.Equal("XFER", releve.Operations[2].Type);
        Assert.Equal(-483.45m, releve.Solde);
        Assert.Equal(new DateOnly(2026, 10, 27), releve.DateSolde);
    }

    [Fact]
    public void Lire_OfxXml_AvecBalisesFermantes()
    {
        var releve = ReleveOfx.LireTexte("""
            <?xml version="1.0" encoding="UTF-8"?>
            <OFX><BANKMSGSRSV1><STMTTRNRS><STMTRS><BANKTRANLIST>
            <STMTTRN><TRNTYPE>DEBIT</TRNTYPE><DTPOSTED>20261003120000[+1:CET]</DTPOSTED><TRNAMT>-8,50</TRNAMT>
            <FITID>X9</FITID><NAME>BOULANGERIE</NAME><MEMO>PAIEMENT CARTE</MEMO></STMTTRN>
            </BANKTRANLIST><LEDGERBAL><BALAMT>100.00</BALAMT><DTASOF>20261003</DTASOF></LEDGERBAL></STMTRS></STMTTRNRS></BANKMSGSRSV1></OFX>
            """);

        var operation = Assert.Single(releve.Operations);
        Assert.Equal(-8.50m, operation.Montant);
        Assert.Equal(new DateOnly(2026, 10, 3), operation.Date);
        Assert.Equal("BOULANGERIE PAIEMENT CARTE", operation.Libelle);
        Assert.Equal(100m, releve.Solde);
    }

    [Fact]
    public void Lire_SansFitid_IdentifiantStable()
    {
        var texte = Ofx("<STMTTRN>\n<TRNTYPE>DEBIT\n<DTPOSTED>20261005\n<TRNAMT>-3.00\n<NAME>CAFE\n</STMTTRN>");

        Assert.Equal(ReleveOfx.LireTexte(texte).Operations[0].Identifiant, ReleveOfx.LireTexte(texte).Operations[0].Identifiant);
    }

    [Fact]
    public void Lire_FichierWindows1252_AccentsConserves()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var octets = Encoding.GetEncoding(1252).GetBytes(Ofx(Ligne("DEBIT", "20261005", "-12.00", "E1", "CB PÂTISSERIE DÉLICES")));

        Assert.Equal("CB PÂTISSERIE DÉLICES", ReleveOfx.LireTexte(ReleveOfx.Decoder(octets)).Operations[0].Libelle);
    }

    [Fact]
    public void Lire_PasUnOfx_EstRefuse()
    {
        Assert.Throws<FormatException>(() => ReleveOfx.LireTexte("Date;Libellé;Montant"));
    }

    [Theory]
    [InlineData("CB  COFIDIS AMAZON   30/08/26", "CB COFIDIS AMAZON")]
    [InlineData("CB CARREFOUR 14/10", "CB CARREFOUR")]
    [InlineData("PRLV SEPA FREE MOBILE", "PRLV SEPA FREE MOBILE")]
    [InlineData("CARTE 09/10 BOULANGERIE DU PORT", "CARTE BOULANGERIE DU PORT")]
    [InlineData("CARTE 30/09 CAFE   *EN LIGNE", "CARTE CAFE *EN LIGNE")]
    [InlineData("VIR FACTURE 12/2026", "VIR FACTURE 12/2026")]
    public void NettoyerLibelle(string brut, string attendu)
    {
        Assert.Equal(attendu, ReleveOfx.NettoyerLibelle(brut));
    }

    // ---- QIF ----

    private const string QifExemple = "!Type:Bank\r\nD11/10/2026\r\nT21.75\r\nPVIR INST M DUPONT\r\n^\r\n" +
                                      "D05/10/2026\r\nT-12.00\r\nPCARTE 03/10 BOULANGERIE DU PORT\r\n^\r\n" +
                                      "D05/10/2026\r\nT-12.00\r\nPCARTE 03/10 BOULANGERIE DU PORT\r\n^\r\n" +
                                      "D29/09/2026\r\nT-1,234.50\r\nPPRLV SEPA ASSURANCE\r\nMCONTRAT 42\r\n^\r\n";

    [Fact]
    public void Qif_OperationsLues()
    {
        var releve = ReleveQif.LireTexte(QifExemple);

        Assert.Equal(4, releve.Operations.Count);
        Assert.Null(releve.Solde);
        Assert.Null(releve.Compte);
        var virement = releve.Operations[0];
        Assert.Equal(new DateOnly(2026, 10, 11), virement.Date);
        Assert.Equal(21.75m, virement.Montant);
        Assert.Equal("VIR INST M DUPONT", virement.Libelle);
        Assert.Equal("CARTE BOULANGERIE DU PORT", releve.Operations[1].Libelle);
        Assert.Equal(-1234.50m, releve.Operations[3].Montant);
        Assert.Equal("PRLV SEPA ASSURANCE CONTRAT 42", releve.Operations[3].Libelle);
    }

    [Fact]
    public void Qif_OperationsIdentiquesDuMemeJour_GardeesEtIdentifiantsStables()
    {
        var premier = ReleveQif.LireTexte(QifExemple).Operations;
        // Export suivant : une opération en plus, les identifiants des autres ne changent pas (doublons reconnus).
        var suivant = ReleveQif.LireTexte("!Type:Bank\nD12/10/2026\nT-5.00\nPCARTE 11/10 CAFE\n^\n" + QifExemple.Replace("!Type:Bank\r\n", "")).Operations;

        Assert.NotEqual(premier[1].Identifiant, premier[2].Identifiant);
        Assert.Equal(premier.Select(o => o.Identifiant), suivant.Skip(1).Select(o => o.Identifiant));
    }

    [Fact]
    public void Qif_DatesMoisJour_Reconnues()
    {
        var releve = ReleveQif.LireTexte("!Type:Bank\nD10/25/2026\nT-3.00\nPCAFE\n^\nD10/05/26\nT-4.00\nPTHE\n^\n");

        Assert.Equal(new DateOnly(2026, 10, 25), releve.Operations[0].Date);
        Assert.Equal(new DateOnly(2026, 10, 5), releve.Operations[1].Date);
    }

    [Fact]
    public void Qif_DescriptionDuCompte_Ignoree()
    {
        var releve = ReleveQif.LireTexte("!Account\nNCompte joint\nTBank\n^\n!Type:Bank\nD02/10/2026\nT-9.90\nPMUSIQUE\n^\n");

        var operation = Assert.Single(releve.Operations);
        Assert.Equal("MUSIQUE", operation.Libelle);
    }

    [Fact]
    public void Qif_Windows1252_AccentsConserves()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var octets = Encoding.GetEncoding(1252).GetBytes("!Type:Bank\nD02/10/2026\nT-9.90\nPCB PÂTISSERIE DÉLICES\n^\n");

        Assert.Equal("CB PÂTISSERIE DÉLICES", ReleveQif.LireTexte(ReleveQif.Decoder(octets)).Operations[0].Libelle);
    }

    [Fact]
    public void Qif_PasUnQif_EstRefuse()
    {
        Assert.Throws<FormatException>(() => ReleveQif.LireTexte("Date;Libellé;Montant"));
    }

    [Fact]
    public void Releves_ReconnaitLeFormat()
    {
        var dossier = Directory.CreateTempSubdirectory();
        try
        {
            var qif = Path.Combine(dossier.FullName, "releve.txt");
            File.WriteAllText(qif, QifExemple);
            var ofx = Path.Combine(dossier.FullName, "releve.dat");
            File.WriteAllText(ofx, Ofx(Ligne("DEBIT", "20261005", "-12.00", "E1", "CAFE")));

            Assert.Equal(4, Releves.Lire(qif).Operations.Count);
            Assert.Equal("E1", Assert.Single(Releves.Lire(ofx).Operations).Identifiant);
        }
        finally
        {
            dossier.Delete(recursive: true);
        }
    }

    // ---- Rapprochement ----

    private static CompteBancaire CompteOctobre()
    {
        var configuration = DonneesExcel.ConfigurationOctobre2026();
        configuration.Regles.AddRange(RegleClassement.ParDefaut);
        var compte = new CompteBancaire(configuration);
        compte.CreerMoisSuivant();
        return compte;
    }

    private static ReleveBancaire Releve(params string[] lignes) => ReleveOfx.LireTexte(Ofx(lignes));

    [Fact]
    public void Preparer_MemeMontantEtLibelleProche_Rapprochee()
    {
        var plan = ImportReleve.Preparer(CompteOctobre(), Releve(
            Ligne("XFER", "20261005", "-801.00", "L1", "PRLV SEPA LOYER SCI DES PINS"),
            Ligne("XFER", "20261008", "-18.99", "L2", "PRLV SEPA SPOTIFY")));

        Assert.All(plan.Lignes, l => Assert.Equal(StatutImport.Rapprochee, l.Statut));
        Assert.Equal("Loyer", plan.Lignes[0].Choix!.Libelle);
        Assert.Equal("Spotify", plan.Lignes[1].Choix!.Libelle);
        Assert.Empty(plan.MoisACreer);
    }

    [Fact]
    public void Preparer_MontantDifferent_MontantAjuste()
    {
        var plan = ImportReleve.Preparer(CompteOctobre(), Releve(Ligne("XFER", "20261012", "-152.30", "E1", "PRLV SEPA EDF ELECTRICITE")));

        var ligne = Assert.Single(plan.Lignes);
        Assert.Equal(StatutImport.MontantAjuste, ligne.Statut);
        Assert.Equal("Électricité", ligne.Choix!.Libelle);
    }

    [Fact]
    public void Preparer_SalaireRecu_RevenuRecu()
    {
        var plan = ImportReleve.Preparer(CompteOctobre(), Releve(Ligne("CREDIT", "20261028", "+2650.40", "S1", "VIR SALAIRE")));

        var ligne = Assert.Single(plan.Lignes);
        Assert.Equal(StatutImport.RevenuRecu, ligne.Statut);
        Assert.Equal("Salaire", ligne.Choix!.Libelle);
    }

    [Fact]
    public void Preparer_PaiementCarte_NouvelleAvecEnveloppe()
    {
        var plan = ImportReleve.Preparer(CompteOctobre(), Releve(
            Ligne("DEBIT", "20261010", "-64.20", "C1", "CB CARREFOUR MARKET 09/10/26"),
            Ligne("DEBIT", "20261011", "-45.00", "C2", "CB STATION TOTAL 10/10/26"),
            Ligne("DEBIT", "20261012", "-41.42", "C3", "CB COFIDIS AMAZON 11/10/26")));

        Assert.All(plan.Lignes, l => Assert.Equal(StatutImport.Nouvelle, l.Statut));
        Assert.Equal(new[] { "Courses", "Carburant", null }, plan.Lignes.Select(l => l.Enveloppe));
    }

    [Fact]
    public void Preparer_PrelevementMontantUnique_RapprocheMemeSansLibelle()
    {
        var plan = ImportReleve.Preparer(CompteOctobre(), Releve(Ligne("XFER", "20261006", "-45.00", "V1", "PRLV SEPA VEOLIA")));

        Assert.Equal(StatutImport.Rapprochee, plan.Lignes[0].Statut);
        Assert.Equal("Eau", plan.Lignes[0].Choix!.Libelle);
    }

    [Fact]
    public void Preparer_DeuxMontantsIdentiquesSansIndice_Nouvelle()
    {
        // Deux forfaits à 9,99 € : sans libellé proche, on ne devine pas lequel.
        var plan = ImportReleve.Preparer(CompteOctobre(), Releve(Ligne("XFER", "20261005", "-9.99", "M1", "PRLV SEPA OPERATEUR")));

        Assert.Equal(StatutImport.Nouvelle, plan.Lignes[0].Statut);
        Assert.Contains(plan.Lignes[0].Candidats, c => c.Libelle == "Mobile enfant 1");
    }

    [Fact]
    public void Appliquer_PointeAjusteAjouteEtMarqueLesRevenus()
    {
        var compte = CompteOctobre();
        var plan = ImportReleve.Preparer(compte, Releve(
            Ligne("XFER", "20261005", "-801.00", "L1", "PRLV SEPA LOYER"),
            Ligne("XFER", "20261012", "-152.30", "E1", "PRLV SEPA EDF ELECTRICITE"),
            Ligne("CREDIT", "20261028", "+2650.40", "S1", "VIR SALAIRE"),
            Ligne("DEBIT", "20261010", "-64.20", "C1", "CB CARREFOUR MARKET 09/10/26")));

        var resultat = ImportReleve.Appliquer(compte, plan);

        Assert.Equal((1, 1, 1, 1), (resultat.Rapprochees, resultat.Ajustees, resultat.RevenusRecus, resultat.Nouvelles));
        var octobre = compte.Mois[0];
        var loyer = octobre.Operations.Single(o => o.Libelle == "Loyer");
        Assert.True(loyer.Pointee);
        Assert.Equal("L1", loyer.IdentifiantBanque);
        Assert.Equal(152.30m, octobre.Operations.Single(o => o.Libelle == "Électricité").Debit);
        var salaire = octobre.Revenus.Single(r => r.Nom == "Salaire");
        Assert.True(salaire.Recu);
        Assert.Equal(2650.40m, salaire.Montant);
        var carrefour = octobre.Operations.Single(o => o.IdentifiantBanque == "C1");
        Assert.Equal("CB CARREFOUR MARKET", carrefour.Libelle);
        Assert.Equal(("Courses", 64.20m, true), (carrefour.Enveloppe, carrefour.Debit, carrefour.Pointee));
    }

    [Fact]
    public void Appliquer_RetientLaDerniereOperationImportee()
    {
        var compte = CompteOctobre();
        Assert.Null(compte.DernierMoisImporte);
        ImportReleve.Appliquer(compte, ImportReleve.Preparer(compte, Releve(
            Ligne("XFER", "20261005", "-801.00", "L1", "PRLV SEPA LOYER"),
            Ligne("DEBIT", "20261012", "-64.20", "C1", "CB CARREFOUR MARKET"))));

        Assert.Equal(new DateOnly(2026, 10, 12), compte.DerniereOperationImportee);
        Assert.Equal(new PeriodeMois(2026, 10), compte.DernierMoisImporte);

        // Un relevé plus ancien ne recule pas la date.
        ImportReleve.Appliquer(compte, ImportReleve.Preparer(compte, Releve(
            Ligne("DEBIT", "20261008", "-12.00", "C0", "CB BOULANGERIE"))));
        Assert.Equal(new DateOnly(2026, 10, 12), compte.DerniereOperationImportee);

        var chemin = Path.Combine(Path.GetTempPath(), $"import-{Guid.NewGuid():N}.db");
        try
        {
            compte.DateDernierImport = new DateOnly(2026, 10, 15);
            new GestionCompte.Data.DepotSqlite(chemin).Enregistrer(compte);
            var relu = new GestionCompte.Data.DepotSqlite(chemin).Charger()!;
            Assert.Equal((new DateOnly(2026, 10, 12), new DateOnly(2026, 10, 15)), (relu.DerniereOperationImportee, relu.DateDernierImport));
        }
        finally
        {
            File.Delete(chemin);
        }
    }

    [Fact]
    public void Appliquer_UneDeuxiemeFois_AucunDoublon()
    {
        var compte = CompteOctobre();
        var releve = Releve(
            Ligne("XFER", "20261005", "-801.00", "L1", "PRLV SEPA LOYER"),
            Ligne("DEBIT", "20261010", "-64.20", "C1", "CB CARREFOUR MARKET"));
        ImportReleve.Appliquer(compte, ImportReleve.Preparer(compte, releve));
        var nombre = compte.Mois[0].Operations.Count;

        var second = ImportReleve.Preparer(compte, releve);
        var resultat = ImportReleve.Appliquer(compte, second);

        Assert.All(second.Lignes, l => Assert.Equal(StatutImport.DejaImportee, l.Statut));
        Assert.Equal(0, resultat.Total);
        Assert.Equal(nombre, compte.Mois[0].Operations.Count);
    }

    [Fact]
    public void Appliquer_RetientLImportSurChaqueLigneValidee()
    {
        var compte = CompteOctobre();
        var maintenant = new DateTime(2026, 11, 11, 23, 10, 0);
        ImportReleve.Appliquer(compte, ImportReleve.Preparer(compte, Releve(
            Ligne("XFER", "20261005", "-801.00", "L1", "PRLV SEPA LOYER"),
            Ligne("CREDIT", "20261028", "+2650.40", "S1", "VIR SALAIRE"),
            Ligne("DEBIT", "20261010", "-64.20", "C1", "CB CARREFOUR MARKET 09/10/26"))), maintenant);

        var octobre = compte.Mois[0];
        var loyer = octobre.Operations.Single(o => o.Libelle == "Loyer").Trace!;
        Assert.Equal(new TraceImport(maintenant, new DateOnly(2026, 10, 5), "PRLV SEPA LOYER", -801m), loyer);
        Assert.Equal(2650.40m, octobre.Revenus.Single(r => r.Recu).Trace!.Montant);
        var carrefour = octobre.Operations.Single(o => o.IdentifiantBanque == "C1").Trace!;
        Assert.Equal("CB CARREFOUR MARKET 09/10/26", carrefour.LibelleBanque);
        Assert.Contains("Validée par l'import du 11/11/2026 à 23:10.", carrefour.Texte());
        Assert.Contains("10/10/2026 « CB CARREFOUR MARKET 09/10/26 » \u221264,20 €", carrefour.Texte());
        Assert.All(octobre.Operations.Where(o => o.IdentifiantBanque is null), o => Assert.Null(o.Trace));
        // Date de valeur : date du relevé, pour les opérations rapprochées comme pour les nouvelles.
        Assert.Equal(new DateOnly(2026, 10, 5), octobre.Operations.Single(o => o.Libelle == "Loyer").DateValeur);
        Assert.Equal(new DateOnly(2026, 10, 10), octobre.Operations.Single(o => o.IdentifiantBanque == "C1").DateValeur);
        Assert.All(octobre.Operations.Where(o => o.IdentifiantBanque is null), o => Assert.Null(o.DateValeur));
    }

    [Fact]
    public void Preparer_DejaValideeParUnAutreImport_DecocheeEtSignalee()
    {
        // Même relevé en OFX puis en QIF : les identifiants diffèrent, la date et le montant non.
        var compte = CompteOctobre();
        ImportReleve.Appliquer(compte, ImportReleve.Preparer(compte, Releve(
            Ligne("DEBIT", "20261010", "-64.20", "C1", "CB CARREFOUR MARKET"))), new DateTime(2026, 11, 5, 8, 30, 0));

        var plan = ImportReleve.Preparer(compte, Releve(
            Ligne("DEBIT", "20261010", "-64.20", "AUTRE-ID", "CB CARREFOUR MARKET"),
            Ligne("DEBIT", "20261010", "-64.20", "AUTRE-ID-2", "CB CARREFOUR MARKET"),
            Ligne("DEBIT", "20261011", "-64.20", "AUTRE-ID-3", "CB CARREFOUR MARKET")));

        var doublon = plan.Lignes.Single(l => l.Source.Identifiant == "AUTRE-ID");
        Assert.False(doublon.Importer);
        Assert.Contains("Déjà validée le 05/11/2026", doublon.Verification);
        Assert.Contains("import du 05/11/2026 à 08:30", doublon.Verification);
        // Une seule ligne validée ce jour-là : la deuxième du même jour, et celle du lendemain, sont nouvelles.
        Assert.True(plan.Lignes.Single(l => l.Source.Identifiant == "AUTRE-ID-2").Importer);
        Assert.Null(plan.Lignes.Single(l => l.Source.Identifiant == "AUTRE-ID-3").Verification);
    }

    [Fact]
    public void Appliquer_ChoixUtilisateur_Respecte()
    {
        var compte = CompteOctobre();
        var plan = ImportReleve.Preparer(compte, Releve(
            Ligne("XFER", "20261005", "-9.99", "M1", "PRLV SEPA OPERATEUR"),
            Ligne("DEBIT", "20261010", "-20.00", "C1", "CB MAGASIN"),
            Ligne("DEBIT", "20261011", "-5.00", "C2", "CB CAFE")));
        plan.Lignes[0].Choix = plan.Lignes[0].Candidats.Single(c => c.Libelle == "Mobile");
        plan.Lignes[1].Enveloppe = "Courses";
        plan.Lignes[2].Importer = false;

        var resultat = ImportReleve.Appliquer(compte, plan);

        var octobre = compte.Mois[0];
        Assert.True(octobre.Operations.Single(o => o.Libelle == "Mobile").Pointee);
        Assert.False(octobre.Operations.Single(o => o.Libelle == "Mobile enfant 1").Pointee);
        Assert.Equal("Courses", octobre.Operations.Single(o => o.IdentifiantBanque == "C1").Enveloppe);
        Assert.DoesNotContain(octobre.Operations, o => o.IdentifiantBanque == "C2");
        Assert.Equal(1, resultat.Ignorees);
    }

    [Fact]
    public void MoisPasEncoreCree_ProposeEtCreeLesMois()
    {
        var compte = CompteOctobre();
        var plan = ImportReleve.Preparer(compte, Releve(
            Ligne("XFER", "20261205", "-801.00", "L3", "PRLV SEPA LOYER"),
            Ligne("XFER", "20261105", "-801.00", "L2", "PRLV SEPA LOYER")));

        Assert.Equal(new[] { new PeriodeMois(2026, 11), new PeriodeMois(2026, 12) }, plan.MoisACreer);
        Assert.All(plan.Lignes, l => Assert.Equal(StatutImport.Rapprochee, l.Statut));
        Assert.Single(compte.Mois);

        var resultat = ImportReleve.Appliquer(compte, plan);

        Assert.Equal(3, compte.Mois.Count);
        Assert.Equal(plan.MoisACreer, resultat.MoisCrees);
        Assert.True(compte.Mois[2].Operations.Single(o => o.Libelle == "Loyer").Pointee);
    }

    [Fact]
    public void DateAnterieureAuMoisEnCours_RangeeDansLeMoisEnCoursAvecAlerte()
    {
        var compte = CompteOctobre();
        var novembre = new PeriodeMois(2026, 11);
        var releve = Releve(
            Ligne("DEBIT", "20261030", "-14.90", "P1", "CB PHARMACIE"),
            Ligne("DEBIT", "20261103", "-20.00", "B1", "CB BOULANGERIE"));

        var plan = ImportReleve.Preparer(compte, releve, novembre);

        var pharmacie = plan.Lignes.Single(l => l.Source.Identifiant == "P1");
        Assert.True(pharmacie.DateAnterieure);
        Assert.Equal(novembre, pharmacie.Periode);
        Assert.Equal(new PeriodeMois(2026, 10), pharmacie.PeriodeDate);
        Assert.True(pharmacie.Importer);
        Assert.False(plan.Lignes.Single(l => l.Source.Identifiant == "B1").DateAnterieure);
        Assert.Equal(novembre, plan.MoisCourant);

        ImportReleve.Appliquer(compte, plan);
        Assert.Contains(compte.Mois[1].Operations, o => o.Libelle == "CB PHARMACIE");
        Assert.DoesNotContain(compte.Mois[0].Operations, o => o.Libelle == "CB PHARMACIE");
    }

    [Fact]
    public void DateAnterieure_PeutAllerDansSonMois()
    {
        var compte = CompteOctobre();
        var releve = Releve(Ligne("DEBIT", "20261030", "-14.90", "P1", "CB PHARMACIE"));

        var plan = ImportReleve.Preparer(compte, releve, new PeriodeMois(2026, 11), new Dictionary<string, bool> { ["P1"] = true });

        Assert.True(plan.Lignes[0].DateAnterieure);
        Assert.Equal(new PeriodeMois(2026, 10), plan.Lignes[0].Periode);
        Assert.Empty(plan.MoisACreer);
    }

    [Fact]
    public void DateAnterieure_MemeMontantDansLeMoisEnCours_RattacheeAVerifier()
    {
        var compte = CompteOctobre();
        compte.CreerMoisSuivant().Operations.Add(new Operation("Crunchyroll", debit: 17.77m));

        var plan = ImportReleve.Preparer(compte, Releve(Ligne("DEBIT", "20261030", "-17.77", "W1", "CB WERO 29/10")), new PeriodeMois(2026, 11));

        var ligne = plan.Lignes.Single();
        Assert.Equal(new PeriodeMois(2026, 11), ligne.Periode);
        Assert.Equal("Crunchyroll", ligne.Choix?.Libelle);
        Assert.Contains("Même montant que « Crunchyroll »", ligne.Verification);
        Assert.True(ligne.AVerifier);

        ligne.Choix = null;
        Assert.False(ligne.AVerifier);
    }

    [Fact]
    public void DateAnterieure_MemeMontantEnAttenteDansLeMoisDeLaDate_RangeeDansCeMois()
    {
        var compte = CompteOctobre();
        compte.Mois[0].Operations.Add(new Operation("Crunchyroll", debit: 17.77m));
        compte.CreerMoisSuivant();

        var plan = ImportReleve.Preparer(compte, Releve(Ligne("DEBIT", "20261030", "-17.77", "W1", "CB WERO 29/10")), new PeriodeMois(2026, 11));

        var ligne = plan.Lignes.Single();
        Assert.Equal(new PeriodeMois(2026, 10), ligne.Periode);
        Assert.Equal("Crunchyroll", ligne.Choix?.Libelle);
        Assert.Contains("en Octobre 2026", ligne.Verification);

        // Choix de l'utilisateur : dans le mois en cours.
        var autre = ImportReleve.Preparer(compte, Releve(Ligne("DEBIT", "20261030", "-17.77", "W1", "CB WERO 29/10")),
            new PeriodeMois(2026, 11), new Dictionary<string, bool> { ["W1"] = false });
        Assert.Equal(new PeriodeMois(2026, 11), autre.Lignes.Single().Periode);
    }

    [Fact]
    public void DateAnterieure_MemeMontantDejaPointeALaMain_DecocheeAVerifier()
    {
        var compte = CompteOctobre();
        compte.Mois[0].Operations.Add(new Operation("Crunchyroll", debit: 17.77m) { Pointee = true });
        compte.CreerMoisSuivant();

        var plan = ImportReleve.Preparer(compte, Releve(Ligne("DEBIT", "20261030", "-17.77", "W1", "CB WERO 29/10")), new PeriodeMois(2026, 11));

        var ligne = plan.Lignes.Single();
        Assert.Equal(new PeriodeMois(2026, 11), ligne.Periode);
        Assert.True(ligne.DejaComptee);
        Assert.False(ligne.Importer);
        Assert.StartsWith("Déjà comptée en Octobre 2026 ? « Crunchyroll »", ligne.Verification);
        Assert.False(ligne.AVerifier);

        ligne.Importer = true;
        Assert.True(ligne.AVerifier);
    }

    [Fact]
    public void PremierRelevé_MoisJusteAvantLePremierMois_ImporteDansLeMoisEnCours()
    {
        var compte = CompteOctobre();
        compte.Mois[0].Operations.Add(new Operation("Crunchyroll", debit: 17.77m));
        var octobre = new PeriodeMois(2026, 10);
        var releve = Releve(
            Ligne("DEBIT", "20260830", "-10.00", "A1", "CB AOUT"),
            Ligne("XFER", "20260929", "-17.77", "W1", "VIR INST Wero MATTHIEU B"));

        var plan = ImportReleve.Preparer(compte, releve, octobre, new Dictionary<string, bool> { ["W1"] = true });

        Assert.Equal(StatutImport.AvantDebut, plan.Lignes.Single(l => l.Source.Identifiant == "A1").Statut);
        var wero = plan.Lignes.Single(l => l.Source.Identifiant == "W1");
        Assert.Equal(octobre, wero.Periode);
        Assert.True(wero.DateAnterieure);
        Assert.False(wero.PeutAllerDansSonMois);
        Assert.True(wero.Importer);
        Assert.Equal("Crunchyroll", wero.Choix?.Libelle);
        Assert.True(wero.AVerifier);
    }

    [Fact]
    public void DateAnterieure_AvantLePremierMois_ResteIgnoree()
    {
        var plan = ImportReleve.Preparer(CompteOctobre(), Releve(Ligne("DEBIT", "20260915", "-10.00", "V1", "CB AVANT")),
            new PeriodeMois(2026, 11));

        Assert.Equal(StatutImport.AvantDebut, plan.Lignes[0].Statut);
        Assert.False(plan.Lignes[0].Importer);
    }

    [Fact]
    public void OperationAvantLePremierMois_Ignoree()
    {
        var plan = ImportReleve.Preparer(CompteOctobre(), Releve(Ligne("DEBIT", "20260915", "-10.00", "V1", "CB AVANT")));

        Assert.Equal(StatutImport.AvantDebut, plan.Lignes[0].Statut);
        Assert.False(plan.Lignes[0].Importer);
        Assert.Empty(plan.MoisACreer);
    }

    [Fact]
    public void SoldePointe_SoldeInitialPlusRevenusRecusEtOperationsPointees()
    {
        var compte = CompteOctobre();
        compte.Configuration.SoldeInitial = 100m;
        ImportReleve.Appliquer(compte, ImportReleve.Preparer(compte, Releve(
            Ligne("XFER", "20261005", "-801.00", "L1", "PRLV SEPA LOYER"),
            Ligne("CREDIT", "20261028", "+2650.40", "S1", "VIR SALAIRE"))));

        Assert.Equal(100m - 801m + 2650.40m, ImportReleve.SoldePointe(compte));
    }

    [Fact]
    public void SoldePointe_JusquALaDateDuReleve_IgnoreLesMoisSuivants()
    {
        var compte = CompteOctobre();
        compte.Configuration.SoldeInitial = 100m;
        compte.Mois[0].Revenus[0].Recu = true;
        var novembre = compte.CreerMoisSuivant();
        novembre.Revenus[0].Recu = true;
        novembre.Operations[0].Pointee = true;

        var octobre = 100m + compte.Mois[0].Revenus[0].Montant;
        Assert.Equal(octobre, ImportReleve.SoldePointe(compte, new DateOnly(2026, 10, 27)));
        // Relevé antérieur au premier mois : seul le solde de départ compte.
        Assert.Equal(100m, ImportReleve.SoldePointe(compte, new DateOnly(2026, 9, 27)));
        Assert.True(ImportReleve.SoldePointe(compte) != octobre);
    }

    [Theory]
    [InlineData("PRLV SEPA FREE MOBILE", "Mobile enfant 1", 0.5)]
    [InlineData("PRLV SEPA LOYER", "Loyer", 1.0)]
    [InlineData("CB CARREFOUR", "Loyer", 0.0)]
    [InlineData("PRLV SEPA EDF ELECTRICITE", "Électricité :", 1.0)]
    public void Ressemblance_MotsCommunsSansAccents(string a, string b, double attendu)
    {
        Assert.Equal(attendu, ImportReleve.Ressemblance(a, b), 3);
    }

    [Fact]
    public void Regles_MotEntierSeulement()
    {
        var enveloppes = new[] { "Carburant" };
        var regles = RegleClassement.ParDefaut;

        Assert.Equal("Carburant", ImportReleve.EnveloppePour(regles, "CB BP STATION", enveloppes));
        Assert.Null(ImportReleve.EnveloppePour(regles, "CB BPCE ASSURANCE", enveloppes));
        Assert.Null(ImportReleve.EnveloppePour(regles, "CB LECLERC", enveloppes));
        Assert.Equal("CARREFOUR", ImportReleve.MotCleSuggere("CB CARREFOUR MARKET"));
    }

    // ---- Fin de mois : salaire ou loyer du mois suivant ----

    /// <summary>Octobre avec le salaire et le loyer déjà importés.</summary>
    private static CompteBancaire CompteOctobreRegle()
    {
        var compte = CompteOctobre();
        var octobre = compte.Mois[0];
        var salaire = octobre.Revenus.First(r => r.Nom == "Salaire");
        salaire.Recu = true;
        salaire.IdentifiantBanque = "ANCIEN-SALAIRE";
        var loyer = octobre.Operations.First(o => o.Libelle == "Loyer");
        loyer.Pointee = true;
        loyer.IdentifiantBanque = "ANCIEN";
        return compte;
    }

    [Fact]
    public void Preparer_FinDeMois_RattacheeAuMoisSuivant()
    {
        var plan = ImportReleve.Preparer(CompteOctobreRegle(), Releve(
            Ligne("CREDIT", "20261030", "+2600.00", "F1", "VIR FREE RESEAU"),
            Ligne("DEBIT", "20261030", "-801.00", "D1", "VIR INST DUPONT MARIE")),
            new PeriodeMois(2026, 10));

        var novembre = new PeriodeMois(2026, 11);
        Assert.All(plan.Lignes, l => Assert.Equal(novembre, l.Periode));
        Assert.All(plan.Lignes, l => Assert.Equal(novembre, l.AutreMois));
        Assert.Equal(new[] { "Loyer", "Salaire" }, plan.Lignes.Select(l => l.Choix!.Libelle));
        Assert.Equal(new[] { novembre }, plan.MoisACreer);
        Assert.All(plan.Lignes, l => Assert.Null(l.Verification));
    }

    [Fact]
    public void Preparer_FinDeMois_AvantLe25_ResteDansSonMois()
    {
        var plan = ImportReleve.Preparer(CompteOctobreRegle(), Releve(Ligne("CREDIT", "20261024", "+2600.00", "F1", "VIR FREE RESEAU")));

        var ligne = Assert.Single(plan.Lignes);
        Assert.Equal(new PeriodeMois(2026, 10), ligne.Periode);
        Assert.Null(ligne.AutreMois);
        Assert.Equal(StatutImport.Nouvelle, ligne.Statut);
    }

    [Fact]
    public void Preparer_FinDeMois_DansLesDeuxMois_ResteEtDemandeConfirmation()
    {
        var plan = ImportReleve.Preparer(CompteOctobre(), Releve(Ligne("CREDIT", "20261028", "+2600.00", "S1", "VIR SALAIRE")));

        var ligne = Assert.Single(plan.Lignes);
        Assert.Equal(new PeriodeMois(2026, 10), ligne.Periode);
        Assert.Equal("Salaire", ligne.Choix!.Libelle);
        Assert.Contains("Novembre", ligne.Verification);
        Assert.True(ligne.AVerifier);
        Assert.Empty(plan.MoisACreer);
    }

    [Fact]
    public void Preparer_FinDeMois_ChoixDeLUtilisateur()
    {
        var compte = CompteOctobre();
        var releve = Releve(Ligne("CREDIT", "20261028", "+2600.00", "S1", "VIR SALAIRE"));

        var auSuivant = Assert.Single(ImportReleve.Preparer(compte, releve, null, null, new Dictionary<string, bool> { ["S1"] = true }).Lignes);
        Assert.Equal(new PeriodeMois(2026, 11), auSuivant.Periode);
        Assert.Equal("Salaire", auSuivant.Choix!.Libelle);
        Assert.Null(auSuivant.Verification);

        var regle = CompteOctobreRegle();
        var dansSonMois = Assert.Single(ImportReleve.Preparer(regle, Releve(Ligne("CREDIT", "20261030", "+2600.00", "F1", "VIR FREE")),
            null, null, new Dictionary<string, bool> { ["F1"] = false }).Lignes);
        Assert.Equal(new PeriodeMois(2026, 10), dansSonMois.Periode);
    }

    [Fact]
    public void Preparer_FinDeMois_DejaPointeALaMain_RangeeAuSuivantAVerifier()
    {
        var compte = CompteOctobre();
        compte.Mois[0].Operations.First(o => o.Libelle == "Loyer").Pointee = true;

        var ligne = Assert.Single(ImportReleve.Preparer(compte, Releve(Ligne("DEBIT", "20261030", "-801.00", "D1", "VIR INST DUPONT"))).Lignes);

        Assert.Equal(new PeriodeMois(2026, 11), ligne.Periode);
        Assert.Contains("déjà pointé", ligne.Verification);
    }

    [Fact]
    public void Appliquer_FinDeMois_CreeLeMoisSuivant()
    {
        var compte = CompteOctobreRegle();
        var resultat = ImportReleve.Appliquer(compte, ImportReleve.Preparer(compte, Releve(Ligne("CREDIT", "20261030", "+2600.00", "F1", "VIR FREE RESEAU"))));

        Assert.Equal(1, resultat.RevenusRecus);
        var novembre = compte.Trouver(new PeriodeMois(2026, 11))!;
        Assert.True(novembre.Revenus.First(r => r.Nom == "Salaire").Recu);
    }

    // ---- Début de mois : virement pour le mois précédent ----

    /// <summary>Octobre avec 200 € d'épargne prévus, novembre créé.</summary>
    private static CompteBancaire CompteNovembreAvecEpargne()
    {
        var compte = CompteOctobre();
        compte.Mois[0].Operations.First(o => o.Libelle == "Économie").Debit = 200m;
        compte.CreerMoisSuivant();
        return compte;
    }

    [Fact]
    public void Preparer_DebutDeMois_VirementRangeDansLeMoisPrecedent()
    {
        var plan = ImportReleve.Preparer(CompteNovembreAvecEpargne(), Releve(Ligne("XFER", "20261101", "-200.00", "E1", "VIR LIVRET EPARGNE")),
            new PeriodeMois(2026, 11));

        var ligne = Assert.Single(plan.Lignes);
        var octobre = new PeriodeMois(2026, 10);
        Assert.Equal(octobre, ligne.Periode);
        Assert.Equal(octobre, ligne.AutreMois);
        Assert.Equal("Économie", ligne.Choix!.Libelle);
        Assert.False(ligne.DateAnterieure);
    }

    [Theory]
    [InlineData("20261101", "PRLV SEPA LIVRET")]   // prélèvement : pas concerné
    [InlineData("20261101", "CB LIVRET 01/11")]    // carte : pas concernée
    [InlineData("20261106", "VIR LIVRET EPARGNE")] // après le 5
    public void Preparer_DebutDeMois_SeulementLesVirementsJusquAu5(string date, string libelle)
    {
        var ligne = Assert.Single(ImportReleve.Preparer(CompteNovembreAvecEpargne(), Releve(Ligne("XFER", date, "-200.00", "E1", libelle)),
            new PeriodeMois(2026, 11)).Lignes);

        Assert.Equal(new PeriodeMois(2026, 11), ligne.Periode);
        Assert.Null(ligne.AutreMois);
    }

    [Fact]
    public void Preparer_DebutDeMois_MoisPrecedentNonGere_PasDeChoix()
    {
        var ligne = Assert.Single(ImportReleve.Preparer(CompteOctobre(), Releve(Ligne("XFER", "20261002", "-200.00", "E1", "VIR LIVRET EPARGNE"))).Lignes);

        Assert.Null(ligne.AutreMois);
    }

    [Fact]
    public void Preparer_DebutDeMois_ChoixDeLUtilisateur()
    {
        var compte = CompteNovembreAvecEpargne();
        var releve = Releve(Ligne("XFER", "20261102", "-200.00", "E1", "VIR LIVRET EPARGNE"));

        var gardee = Assert.Single(ImportReleve.Preparer(compte, releve, new PeriodeMois(2026, 11), null,
            new Dictionary<string, bool> { ["E1"] = false }).Lignes);
        Assert.Equal(new PeriodeMois(2026, 11), gardee.Periode);

        ImportReleve.Appliquer(compte, ImportReleve.Preparer(compte, releve, new PeriodeMois(2026, 11)));
        var economie = compte.Trouver(new PeriodeMois(2026, 10))!.Operations.First(o => o.Libelle == "Économie");
        Assert.True(economie.Pointee);
        Assert.Equal("E1", economie.IdentifiantBanque);
    }

    [Fact]
    public void Preparer_DebutDeMois_DansLesDeuxMois_RangeDansLeMoisPrecedent()
    {
        var compte = CompteNovembreAvecEpargne();
        compte.Mois[1].Operations.First(o => o.Libelle == "Économie").Debit = 200m;

        var ligne = Assert.Single(ImportReleve.Preparer(compte, Releve(Ligne("XFER", "20261101", "-200.00", "E1", "VIR LIVRET EPARGNE")),
            new PeriodeMois(2026, 11)).Lignes);

        Assert.Equal(new PeriodeMois(2026, 10), ligne.Periode);
        Assert.Null(ligne.Verification);
    }

    [Fact]
    public void Preparer_DebutDeMois_DejaValideeLeMoisPrecedent_ResteDansSonMois()
    {
        var compte = CompteNovembreAvecEpargne();
        compte.Mois[0].Operations.First(o => o.Libelle == "Économie").Pointee = true;
        compte.Mois[1].Operations.First(o => o.Libelle == "Économie").Debit = 200m;

        var ligne = Assert.Single(ImportReleve.Preparer(compte, Releve(Ligne("XFER", "20261101", "-200.00", "E1", "VIR LIVRET EPARGNE")),
            new PeriodeMois(2026, 11)).Lignes);

        Assert.Equal(new PeriodeMois(2026, 11), ligne.Periode);
        Assert.Equal("Économie", ligne.Choix!.Libelle);
        Assert.Null(ligne.Verification);
    }
}
