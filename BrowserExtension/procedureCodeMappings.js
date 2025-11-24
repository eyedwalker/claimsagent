/**
 * Procedure Code Mappings from InsProcedureCode table
 * Priority: ItemGroupId > ItemId > ItemType pattern matching
 */

// ItemGroupId to V-Code mappings (Priority 1 - Most Specific)
const ITEM_GROUP_MAPPINGS = {
    // Frames
    460713: { code: 'V2020', description: 'Standard Frame' },
    
    // Contact Lenses (Type 17)
    197361: { code: 'V2500', description: 'Therapeutic CL' },
    2892587: { code: 'V2510', description: 'Spherical GP' },
    2892586: { code: 'V2511', description: 'Toric GP' },
    2892589: { code: 'V2512', description: 'Bifocal GP' },
    2892591: { code: 'V2513', description: 'Extended Wear GP' },
    197362: { code: 'V2520', description: 'Disposable CL' },
    197360: { code: 'V2520', description: 'Cosmetic CL' },
    2887210: { code: 'V2521', description: 'Toric CL' },
    3060360: { code: 'V2522', description: 'Multifocal CL' },
    4588938: { code: 'V2523', description: 'Extended Wear' },
    2865522: { code: 'V2531', description: 'Scleral CL' },
    2892594: { code: 'V2599', description: 'Other CL' },
    
    // Specialty Lenses (Type 11)
    198833: { code: 'V2410', description: 'Aspheric Lenses' },
    197432: { code: 'V2781', description: 'Premium Progressive' },
    197438: { code: 'V2781', description: 'Standard Progressive' },
    201018: { code: 'V2781', description: 'Ultra Progressive A' },
    720858: { code: 'V2781', description: 'Ultra Progressive B' },
    1475529: { code: 'V2799', description: 'Near Variable Focus' },
    
    // Materials (Type 10)
    197392: { code: 'V2783', description: 'High Index' },
    
    // Tints & Colors (Type 13)
    197390: { code: 'V2740', description: 'Rose Tint' },
    1362: { code: 'V2745', description: 'Solid Tint' },
    1363: { code: 'V2745', description: 'Gradient Tint' },
    197291: { code: 'V2745', description: 'Double Gradient' },
    197292: { code: 'V2745', description: 'Other Tint' },
    2011324: { code: 'V2745', description: 'Lens Color' },
    1149986: { code: 'V2745', description: 'Solid Glass Tint' },
    
    // Coatings (Type 12 & 15)
    197394: { code: 'V2744', description: 'Photochromic' },
    197393: { code: 'V2744', description: 'Transitions' },
    197430: { code: 'V2762', description: 'Polarized' },
    197363: { code: 'V2750', description: 'Standard AR' },
    197364: { code: 'V2750', description: 'Premium AR' },
    720652: { code: 'V2750', description: 'Ultra Premium AR A' },
    720653: { code: 'V2750', description: 'Ultra Premium AR B' },
    197442: { code: 'V2755', description: 'UV Protection' },
    2212141: { code: 'V2760', description: 'Scratch Coat' },
    197552: { code: 'V2761', description: 'Mirror Coat' }
};

// ItemId to V-Code mappings (Priority 2 - Specific Items)
const ITEM_ID_MAPPINGS = {
    // Base Lenses (Type 9)
    'PL': { code: 'V2100', description: 'Single Vision - Plano' },
    'SV': { code: 'V2100', description: 'Single Vision' },
    'VspIofSv': { code: 'V2100', description: 'VSP Single Vision' },
    'DS': { code: 'V2200', description: 'Distance Single Vision' },
    'BF': { code: 'V2200', description: 'Bifocal' },
    'PG': { code: 'V2200', description: 'Progressive' },
    'LBF': { code: 'V2221', description: 'Lined Bifocal' },
    'TF': { code: 'V2300', description: 'Trifocal' },
    
    // Specialty Lenses (Type 11)
    'FT35': { code: 'V2219', description: 'Flat Top 35' },
    '7x35': { code: 'V2319', description: 'Flat Top 7x35' },
    'FT8X35': { code: 'V2319', description: 'Flat Top 8x35' },
    'DigiBF': { code: 'V2430', description: 'Digital Bifocal' },
    'RDS22DAsph': { code: 'V2430', description: 'Aspheric Bifocal' },
    'DBLB28': { code: 'V2786', description: 'Double Bifocal 28' },
    'DBLD35': { code: 'V2786', description: 'Double Bifocal 35' },
    'FT10X35': { code: 'V2786', description: 'Flat Top 10x35' },
    'FT45': { code: 'V2799', description: 'Flat Top 45' },
    'EXEC': { code: 'V2799', description: 'Executive Lens' },
    'Unity CVx Bifoca': { code: 'V2799', description: 'Unity CVx Bifocal' },
    'Unity CVx12': { code: 'V2799', description: 'Unity CVx 12' },
    'Unity CVx4': { code: 'V2799', description: 'Unity CVx 4' },
    'Unity CVx6': { code: 'V2799', description: 'Unity CVx 6' },
    
    // Materials (Type 10)
    'P155': { code: 'V2782', description: 'Plastic 1.55' },
    'P156': { code: 'V2782', description: 'Plastic 1.56' },
    'P160': { code: 'V2782', description: 'Plastic 1.60' },
    'G160': { code: 'V2782', description: 'Glass 1.60' },
    'G170': { code: 'V2782', description: 'Glass 1.70' },
    'TVX': { code: 'V2782', description: 'Trivex' },
    'P166': { code: 'V2783', description: 'High Index 1.66' },
    'P167': { code: 'V2783', description: 'High Index 1.67' },
    'P170': { code: 'V2783', description: 'High Index 1.70' },
    'P174': { code: 'V2783', description: 'High Index 1.74' },
    'PLY': { code: 'V2784', description: 'Polycarbonate' },
    'G': { code: 'V2799', description: 'Glass' },
    
    // Coatings (Type 12)
    'SYB': { code: 'V2744', description: 'Photochromic Brown' },
    'SYG': { code: 'V2744', description: 'Photochromic Gray' },
    'BTI': { code: 'V2745', description: 'Basic Tint' },
    'AR': { code: 'V2750', description: 'Anti-Reflective' },
    'SC': { code: 'V2760', description: 'Scratch Coat' },
    'GUV': { code: 'V2755', description: 'UV Protection' },
    'BacksideUV': { code: 'V2755', description: 'Backside UV' },
    
    // Edge Work & Extras (Type 14, 16)
    'EDGEPLSH': { code: 'V2799', description: 'Edge Polish' },
    'Edge Coat': { code: 'V2799', description: 'Edge Coating' },
    'EDGETNT': { code: 'V2799', description: 'Edge Tint' },
    'EPP': { code: 'V2799', description: 'Edge Processing' },
    'ERP': { code: 'V2799', description: 'Edge Roll/Polish' },
    'GROVRLFEE': { code: 'V2799', description: 'Rimless/Groove Fee' },
    'E720270': { code: 'V2799', description: 'Special Processing' },
    'HLPOL': { code: 'V2799', description: 'High Light Polish' },
    'POL': { code: 'V2799', description: 'Polish' },
    'ROLPOL': { code: 'V2799', description: 'Roll Polish' },
    'ROLSAT': { code: 'V2799', description: 'Roll Satin' },
    'STDFIN': { code: 'V2799', description: 'Standard Finish' },
    'drillmtfee': { code: 'V2799', description: 'Drill Mount Fee' },
    'SLBOFF': { code: 'V2710', description: 'Slab Off' },
    'PRISM': { code: 'V2715', description: 'Prism' },
    'PRESPRISM': { code: 'V2718', description: 'Prescribed Prism' },
    'OCCLUD': { code: 'V2770', description: 'Occluding Lens' },
    'OVERSIZE': { code: 'V2780', description: 'Oversize Lens' },
    'TechA': { code: 'V2799', description: 'Technical Add-on' },
    'SpecScrWar': { code: 'V2797', description: 'Special Scratch Warranty' },
    
    // Special Transitions
    'XtractiveTransitions': { code: 'V2744', description: 'Transitions Xtractive' },
    'VantagePolarized': { code: 'V2744', description: 'Vantage Polarized' }
};

/**
 * Map Eyefinity item to procedure code using 3-tier priority
 * @param {Object} item - Eyefinity item object
 * @returns {Object|null} - {code, description, retail} or null
 */
function mapEyefinityItemToProcedureCode(item) {
    const itemId = (item.ItemId || '').toString().trim();
    const itemNum = (item.ItemNum || '').toString().trim();
    const itemGroupId = item.ItemGroupId || item.ItemGroupID || null;
    const itemName = (item.ItemName || '').toLowerCase();
    const itemType = item.ItemType || item.ItemTypeId;
    const retail = item.RetailPrice || 0;
    
    // Priority 1: Check ItemGroupId (most specific)
    if (itemGroupId && ITEM_GROUP_MAPPINGS[itemGroupId]) {
        const mapping = ITEM_GROUP_MAPPINGS[itemGroupId];
        return { code: mapping.code, description: mapping.description, retail };
    }
    
    // Priority 2: Check ItemId or ItemNum
    // Try exact ItemId match
    if (itemId && ITEM_ID_MAPPINGS[itemId]) {
        const mapping = ITEM_ID_MAPPINGS[itemId];
        return { code: mapping.code, description: mapping.description, retail };
    }
    
    // Try ItemNum (extract code after ItemType prefix)
    if (itemNum) {
        // ItemNum format: "9 BF", "10 P155", etc.
        const parts = itemNum.split(' ');
        if (parts.length === 2) {
            const code = parts[1];
            if (ITEM_ID_MAPPINGS[code]) {
                const mapping = ITEM_ID_MAPPINGS[code];
                return { code: mapping.code, description: mapping.description, retail };
            }
        }
    }
    
    // Priority 3: Pattern matching based on ItemType and ItemName
    return mapByItemTypeAndName(itemType, itemName, item);
}

/**
 * Fallback pattern matching by ItemType and ItemName
 */
function mapByItemTypeAndName(itemType, itemName, item) {
    const retail = item.RetailPrice || 0;
    
    // Frames (ItemType 1)
    if (itemType === 1 || item.IsFrame) {
        return { code: 'V2020', description: 'Frames', retail };
    }
    
    // Base Lenses (ItemType 9)
    if (itemType === 9 || item.IsLens) {
        if (itemName.includes('single vision') || itemName.includes('plano')) {
            return { code: 'V2100', description: 'Single Vision Lenses', retail };
        }
        if (itemName.includes('bifocal')) {
            return { code: 'V2200', description: 'Bifocal Lenses', retail };
        }
        if (itemName.includes('progressive')) {
            return { code: 'V2781', description: 'Progressive Lenses', retail };
        }
        if (itemName.includes('trifocal')) {
            return { code: 'V2300', description: 'Trifocal Lenses', retail };
        }
    }
    
    // Materials (ItemType 10)
    if (itemType === 10) {
        if (itemName.includes('polycarbonate')) {
            return { code: 'V2784', description: 'Polycarbonate', retail };
        }
        if (itemName.includes('high index') || itemName.includes('hi-index')) {
            return { code: 'V2783', description: 'High Index', retail };
        }
        if (itemName.includes('glass')) {
            return { code: 'V2782', description: 'Glass Lenses', retail };
        }
    }
    
    // Specialty (ItemType 11)
    if (itemType === 11) {
        if (itemName.includes('progressive') || itemName.includes('premium')) {
            return { code: 'V2781', description: 'Progressive Lenses', retail };
        }
        if (itemName.includes('aspheric')) {
            return { code: 'V2410', description: 'Aspheric Lenses', retail };
        }
        if (itemName.includes('flat top')) {
            return { code: 'V2786', description: 'Flat Top Lenses', retail };
        }
    }
    
    // Coatings (ItemType 12)
    if (itemType === 12) {
        if (itemName.includes('photochromic') || itemName.includes('transitions')) {
            return { code: 'V2744', description: 'Photochromic', retail };
        }
        if (itemName.includes('polaroid') || itemName.includes('polarized')) {
            return { code: 'V2762', description: 'Polarized', retail };
        }
        if (itemName.includes('anti-reflect') || itemName.includes('ar')) {
            return { code: 'V2750', description: 'Anti-Reflective', retail };
        }
    }
    
    // Tints (ItemType 13)
    if (itemType === 13) {
        if (itemName.includes('gradient')) {
            return { code: 'V2745', description: 'Gradient Tint', retail };
        }
        if (itemName.includes('solid') || itemName.includes('tint')) {
            return { code: 'V2745', description: 'Solid Tint', retail };
        }
    }
    
    // Edge Work (ItemType 14)
    if (itemType === 14) {
        return { code: 'V2799', description: 'Edge Treatment', retail };
    }
    
    // Premium Coatings (ItemType 15)
    if (itemType === 15) {
        if (itemName.includes('uv')) {
            return { code: 'V2755', description: 'UV Protection', retail };
        }
        if (itemName.includes('scratch')) {
            return { code: 'V2760', description: 'Scratch Resistant', retail };
        }
        if (itemName.includes('mirror')) {
            return { code: 'V2761', description: 'Mirror Coating', retail };
        }
        if (itemName.includes('ar') || itemName.includes('anti-reflect')) {
            return { code: 'V2750', description: 'Anti-Reflective', retail };
        }
    }
    
    // Extras (ItemType 16)
    if (itemType === 16) {
        if (itemName.includes('prism')) {
            return { code: 'V2715', description: 'Prism', retail };
        }
        return { code: 'V2799', description: 'Miscellaneous', retail };
    }
    
    // Contact Lenses (ItemType 17)
    if (itemType === 17) {
        if (itemName.includes('therapeutic')) {
            return { code: 'V2500', description: 'Therapeutic CL', retail };
        }
        if (itemName.includes('extended wear') || itemName.includes('exwear')) {
            return { code: 'V2523', description: 'Extended Wear CL', retail };
        }
        if (itemName.includes('disposable')) {
            return { code: 'V2520', description: 'Disposable CL', retail };
        }
        if (itemName.includes('multifocal')) {
            return { code: 'V2522', description: 'Multifocal CL', retail };
        }
        if (itemName.includes('toric')) {
            return { code: 'V2521', description: 'Toric CL', retail };
        }
        return { code: 'V2501', description: 'Contact Lens', retail };
    }
    
    return null;
}

// Export for use in content.js
if (typeof module !== 'undefined' && module.exports) {
    module.exports = { mapEyefinityItemToProcedureCode };
}
