namespace OFFalloutEditor
{
    public sealed partial class FaceNames
    {
        /// <summary>
        /// Target: the names that can stand for it, the best first. A star is the side, a plus adds a second shape, @ is the amount.
        /// A word and a colon mean a short name that counts only among others of its kind (see Kinds).
        /// </summary>
        private static readonly string[] Table =
        {
            "jawOpen: jawdrop | mouthopen* | openmouth* | jawdown | mouthopenwide | fclmtha | vrma:a | vrmb:aa | vopen | visemeaa | vaa | ocu:aa"
                + " | nv:bigaah | nv:aah | cc:ah | pb:ai | jp:あ",
            "mouthClose: lipstoward | mouthclosed | mouthlipsclose",
            "mouthFunnel: mouthfunnelup*+mouthfunneldown* | lipfunnelerlb+lipfunnelerlt+lipfunnelerrb+lipfunnelerrt | mouthpuckeropen"
                + " | fclmtho | vrma:o | vrmb:oh | visemeo | jp:お",
            "mouthPucker: mouthpuckerup*+mouthpuckerdown* | lippucker* | mouthpuckered | lipspucker | pucker | kiss | mouthkiss | mouthpursing"
                + " | mouthprotusion | mouthnarrow* | fclmthu | vrma:u | vrmb:ou | vtighto | visemeu | nv:oohq | jp:う",
            "mouthLeft: midmouthleft | midmouthl | mouthmoveleft | mouthmovel",
            "mouthRight: midmouthright | midmouthr | mouthmoveright | mouthmover",
            "mouthSmile*: smile* | lipcornerpuller* | mouthcornerpuller* | mouthcornerpull* | mouthsmilesimple* | mouthsmileopen* | smilefullface*"
                + " | smileopenfullface* | fclmthjoy* | fclmthfun* | happy* | joy* | fclalljoy* | fun* | fclallfun* | moodpleasant*",
            "mouthFrown*: frown* | lipcornerdepressor* | mouthcornerdepressor* | mouthcornerdepress* | mouthfrownsimple* | mouthdepression*"
                + " | fclmthsorrow* | sad* | sorrow* | fclallsorrow* | moodsad*",
            "mouthDimple*: dimpler* | dimple*",
            "mouthStretch*: lipstretcher* | mouthwiden* | mouthretraction*",
            "mouthRollLower: mouthrollinlower* | lipsucklb+lipsuckrb | lowerlipin | mouthbottomlipunder",
            "mouthRollUpper: mouthrollinupper* | lipsucklt+lipsuckrt | upperlipin | mouthtoplipunder",
            "mouthShrugLower: chinraiserb | lowerlipout",
            "mouthShrugUpper: chinraisert | upperlipout",
            "mouthPress*: lippressor* | mouthcompression* | liptightener* | mouthtighten*",
            "mouthLowerDown*: mouthdownlower* | lowerlipdepressor* | lowerlipdown* | mouthbottomlipdown* | mouthdroplower*",
            "mouthUpperUp*: mouthupupper* | upperlipraiser* | upperlipup* | mouthtoplipup*",
            "browDown*: browsdown* | browdrop* | browlowerer* | eyebrowdown* | eyebrowsdown* | browin* | fclbrwangry* | angry* | anger*"
                + " | fclallangry* | moodangry*",
            "browInnerUp: browinnerup* | browraiseinner* | innerbrowraiser* | browinnerraise* | eyebrowsinnerup* | browsup* | browup* | browraise*"
                + " | eyebrowsup* | fclbrwsurprised | fclbrwsorrow | surprise | surprised | fclallsurprised | sad | sorrow | moodsad",
            "browOuterUp*: browraiseouter* | outerbrowraiser* | browouterraise* | eyebrowsexternup* | browsup* | browup* | browraise* | eyebrowsup*"
                + " | fclbrwsurprised* | surprise* | surprised* | fclallsurprised*",
            "cheekPuff: cheekpuff* | cheekspuff* | cheekblow* | cheekspuffed",
            "cheekSquint*: cheekraiser* | cheekraise*",
            "noseSneer*: nosewrinkler* | nosewrinkle* | nosescrunch* | noseelevation* | sneer*",
            "eyeBlink*: blink* | eyesclosed* | eyeclosed* | eyeclosure* | eyeclose* | eyesclose* | closeeyes* | eyesblink* | fcleyeclose* | jp:まばたき",
            "eyeSquint*: eyessquint* | squint* | lidtightener* | eyeslit*",
            "eyeWide*: eyeswide* | upperlidraiser* | eyeopenedup* | eyeswideopen* | eyewideopen* | fcleyespread* | fcleyesurprised* | surprise*"
                + " | surprised* | fclallsurprised*",
            "eyeLookUp*: eyeslookup* | lookup*",
            "eyeLookDown*: eyeslookdown* | lookdown*",
            "eyeLookInLeft: eyellookr | eyeslookrightl | eyeslookright@.5 | lookright@.5",
            "eyeLookOutLeft: eyellookl | eyeslookleftl | eyeslookleft@.5 | lookleft@.5",
            "eyeLookInRight: eyerlookl | eyeslookleftr | eyeslookleft@.5 | lookleft@.5",
            "eyeLookOutRight: eyerlookr | eyeslookrightr | eyeslookright@.5 | lookright@.5",
            "tongueOut: vtongueout",
            "jawForward: jawthrust | jawforeward",
            "jawLeft: jawsidewaysleft | jawsidewaysl",
            "jawRight: jawsidewaysright | jawsidewaysr",

            "viseme_sil: vsil | vnone | ocu:sil",
            "viseme_PP: vpp | ocu:pp | vexplosive | vm | nv:bmp | cc:bmp | pb:mbp",
            "viseme_FF: vff | ocu:ff | vdentallip | vf | nv:fv | cc:fv | pb:fv",
            "viseme_TH: vth | ocu:th | vtongueout | nv:th | cc:th",
            "viseme_DD: vdd | ocu:dd | vt | nv:dst | cc:tldn | vtongueup | vtongueraise",
            "viseme_kk: vkk | ocu:kk | vk | nv:k | cc:kghng | vtonguecurlu",
            "viseme_CH: vch | ocu:ch | vaffricate | vsh | nv:chjsh | cc:chj",
            "viseme_SS: vss | ocu:ss | vs | cc:sz | nv:dst | vwide@.4",
            "viseme_nn: vnn | ocu:nn | vl | vn | nv:n | cc:tldn | pb:l | vtongueup | vtongueraise",
            "viseme_RR: vrr | ocu:rr | ver | nv:r | cc:r | cc:er | vtighto@.4",
            "viseme_aa: vaa | ocu:aa | vrmb:aa | vrma:a | fclmtha | vopen | nv:bigaah | nv:aah | cc:ah | pb:ai | jp:あ",
            "viseme_E: ve | ocu:e | vrmb:ee | vrma:e | fclmthe | veh | vee | nv:eh | nv:eee | cc:ae | cc:ee | pb:e | vwide | jp:え",
            "viseme_I: visemeih | vih | vi | ocu:i | vrmb:ih | vrma:i | fclmthi | viy | nv:eee | nv:i | cc:ih | cc:ee | vwide | jp:い",
            "viseme_O: visemeoh | voh | vo | ocu:o | vrmb:oh | vrma:o | fclmtho | vow | nv:oh | cc:oh | pb:o | vtighto@.7+vopen@.4 | jp:お",
            "viseme_U: visemeou | vou | vu | ocu:u | vrmb:ou | vrma:u | fclmthu | vuw | vw | nv:oohq | nv:w | cc:woo | pb:u | pb:wq | vtighto | jp:う",
        };

        /// <summary>Kind, how many of its names a model must have, and the names. "+a" is a name it cannot do without.</summary>
        private static readonly string[] Kinds =
        {
            "ocu 3 pp ff kk dd ss nn rr",
            "vrma 3 +a i u e o",
            "vrmb 3 +aa ih ou ee oh",
            "nv 2 bigaah bmp chjsh dst oohq",
            "cc 3 bmp chj fv kghng tldn sz woo",
            "pb 2 mbp wq fv ai",
            "jp 3 あ い う え お まばたき",
        };
    }
}
