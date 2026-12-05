namespace StudentTrackingPro.API.Models
{
    public class Analysis
    {
        public int Id { get; set; }
        public int OMRFormId { get; set; }
        public double ThetaScore { get; set; }//IRT yapısı için öğrencinin doğru yaptığı sorularun zorluk seviyelerine bakarak hesaplanan yetenek puanı. Sınav okuduktan sonra öğrencinin yetenek puanı bu alana kaydedilir.
        public string? MasteryProbabilitiesJson { get; set; }//BKT yapısı için öğrencinin belirli bir konuyu (kazanımı) yüzde kaç ihtimalle öğrendiğini takip etmektir. Bir sınavda birden fazla kazanım test edildiği için öğrencinin her konu için ayrı bir öğrenme yüzdesi olacaktır.
        public string? PromptString { get; set; }
        public string? AiAnalysisReport { get; set; }
        public DateTime CreationDate { get; set; }

        public OMRForm? OMRForm{ get; set; }
    }
}
