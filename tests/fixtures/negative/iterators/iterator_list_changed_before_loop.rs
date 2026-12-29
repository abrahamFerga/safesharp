fn items(list: &Vec<i32>) -> impl Iterator<Item = i32> + '_ {
    list.iter().copied()
}

fn main() {
    let mut list = vec![1];
    let items = items(&list);
    list.push(2);
    for x in items {
        println!("{x}");
    }
}
