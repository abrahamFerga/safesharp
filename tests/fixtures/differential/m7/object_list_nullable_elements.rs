#![allow(unused, non_snake_case)]
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Count(list: &Vec<Option<Box<Item>>>) -> i32 {
    let mut count = 0;
    for i in list { count += match i { None => 0, Some(i) => i.Value }; }
    count
}
fn Run() -> i32 {
    let mut list = vec![None, Some(item(1)), None];
    list.push(Some(item(2)));
    list.push(None);
    println!("{}", Count(&list));
    list[0] = Some(item(3));
    list[1] = None;
    list.insert(2, None);
    drop(list.remove(3));
    list.reverse();
    for i in &mut list {
        match i { None => print!("-"), Some(i) => { i.Value += 1; print!("{}", i.Id); } }
    }
    println!();
    list[4].as_mut().unwrap().Value *= 2;
    let first = &list[4];
    if let Some(first) = first { println!("{}", first.Value); }
    let isNull = list[0].is_none();
    println!("{}", isNull);
    let mut stack = Vec::new();
    stack.push(None);
    stack.push(Some(item(4)));
    let top = stack.pop().unwrap();
    println!("{}", match &top { None => 0, Some(t) => t.Id });
    println!("{}", stack.pop().unwrap().is_none());
    let mut map = std::collections::BTreeMap::from([(1, None), (2, Some(item(5)))]);
    let v = if map.len() == 2 { Some(item(6)) } else { None };
    map.insert(1, v);
    map.insert(2, None);
    for value in map.values() { print!("{}", match value { None => 0, Some(v) => v.Id }); }
    println!();
    return Count(&list);
}
fn main() { std::process::exit(Run()); }
