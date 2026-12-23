use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Group(groups: &mut BTreeMap<i32, Vec<Box<Item>>>, i: Box<Item>) {
    let key = i.Id % 3;
    if !groups.contains_key(&key) { groups.insert(key, Vec::new()); }
    groups.get_mut(&key).unwrap().push(i);
}
fn main() {
    let mut groups = BTreeMap::new();
    for i in 0..8 { Group(&mut groups, item(i)); }
    for (key, items) in &mut groups {
        for i in items.iter_mut() { i.Value += key; }
        print!("{}\r\n", items.len());
    }
    print!("{}\r\n", groups[&1][2].Value);
    if let Some(mut taken) = groups.remove(&2) {
        taken.push(item(20));
        groups.insert(7, taken);
    }
    print!("{}\r\n", groups[&7][2].Value);
    groups.get_mut(&0).unwrap().clear();
    let mut sum = 0;
    for items in groups.values() { for i in items { sum += i.Value; } }
    print!("{}\r\n", sum);
    std::process::exit(groups.len() as i32);
}
